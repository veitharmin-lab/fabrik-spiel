using Fabrik.Ebenen;
using Fabrik.Sim;

/// <summary>Ein Spieler ohne Plan, und dieselben Werte noch einmal auf dem langen Weg gerechnet.</summary>
static class Fuzz
{
    public static void Play(LevelWorld w, Random r)
    {
        int id = r.Next(1, 4); var p = w.Find(id);
        int what = r.Next(10);
        if (p == null || what == 0) { w.Do(Act.Found, 0, x: r.Next(40), y: r.Next(28)); return; }
        var path = Any(p, r);
        if (what == 9 && r.Next(6) == 0) w.Do(Act.Demolish, id);
        else if (what < 7) w.Do(Act.Switch, id, path, r.Next(3) > 0);
        else w.Do(what == 7 ? Act.Build : Act.Remove, id, path);
    }
    static PartPath Any(Facility p, Random r)
    {
        var (plan, path) = (p.Plan, PartPath.Whole);
        while (plan.Children.Length > 0 && r.Next(6) > 0) { int i = r.Next(plan.Children.Length); path = path.Child(i); plan = plan.Children[i]; }
        return path;
    }
    public static void Poke(LevelWorld w, Facility p, Random r)
    {
        var path = Any(p, r);
        switch (r.Next(4)) { case 0: w.Do(Act.Build, p.Id, path); break; case 1: w.Do(Act.Remove, p.Id, path); break; default: w.Do(Act.Switch, p.Id, path, r.Next(2) == 0); break; }
    }

    /// <summary>Sieht jede einzelne Maschine an, ohne Abkürzung und ohne den Plan als Summe zu benutzen.</summary>
    public static Ability Everything(Facility p, Plan plan, PartPath path)
    {
        if (p.StateOf(path) != PartState.Running) return default;
        if (plan.Rule == Rule.Machine) return plan.Own;
        var parts = plan.Children.Select((c, i) => (c, a: Everything(p, c, path.Child(i)))).ToList();
        if (plan.Rule == Rule.Sum) return new(parts.Sum(x => x.a.Charge), parts.Sum(x => x.a.Discharge), parts.Sum(x => x.a.Room));
        return new(plan.Charges ? parts.Where(x => x.c.Charges).Min(x => x.a.Charge) : 0, plan.Discharges ? parts.Where(x => x.c.Discharges).Min(x => x.a.Discharge) : 0, plan.Stores ? parts.Where(x => x.c.Stores).Min(x => x.a.Room) : 0);
    }
    public static int Price(Facility p, Plan plan, PartPath path) => p.StateOf(path) == PartState.Missing ? 0 : plan.Rule == Rule.Machine ? plan.Cost : plan.Children.Select((c, i) => Price(p, c, path.Child(i))).Sum();
}

/// <summary>Lässt das echte Brett des Spiels einen Wärmespeicher laden und leeren und rechnet daneben mit dem Prototyp mit.</summary>
static class RealBoard
{
    public static (int same, int seconds, long moved) Compare()
    {
        var m = new BoardMap(Layers.Country);
        for (int c = 0; c < m.Count; c++) { m.Ground[c] = Ground.Plain; m.Owner[c] = 0; }
        m.Places.Add(new PlaceSite(4, 14, "Heimat", PlaceTypes.Homes, Climate.Meadow, 1_000, 10_000, 80, Law.None));
        m.Places.Add(new PlaceSite(13, 14, "Ort", PlaceTypes.Industry, Climate.Meadow, 1_500, 1_500, 80, Law.None));
        var b = new Board(1, m);
        void Link(int from, int to) => b.AddLine(new Line(LineKind.Power, from, to, m.Distance(from, to)) { Level = 3 });
        var store = new Station(StationKind.HeatStore, m.Cell(13, 10)); b.Add(store); Link(store.Cell, b.Places[1].Cell);
        for (int i = 0; i < 9; i++) { var s = new Station(StationKind.Solar, m.Cell(8 + i * 2, 6)) { Level = 3 }; b.Add(s); Link(s.Cell, store.Cell); }
        var mine = PlanBook.Get(PlanBook.HeatStore).Own;
        int same = 0, seconds = 3 * 1_200; long stock = store.Stock, moved = 0;
        for (int i = 0; i < seconds; i++)
        {
            long tick = b.Now + World.TicksPerSecond; b.Step(tick, (int)(tick % World.DayTicks));
            stock += (long)store.Taken * PlanBook.Spec.Efficiency / 100 - store.Load; moved += store.Taken + store.Load;
            if (stock == store.Stock && stock <= mine.Room && store.Load <= mine.Discharge && store.Taken <= mine.Charge + mine.Charge / 50) same++; // Taken rechnet am Ende der Leitung, samt Verlust
        }
        return moved == 0 ? (0, seconds, 0) : (same, seconds, moved);
    }
}
