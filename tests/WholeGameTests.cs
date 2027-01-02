using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Fabrik.Sim;
using static ExportTests;

/// <summary>
/// Teil "ganzes": ein ganzes Spiel auf einmal. Echte Regionen mit Kohle, Wind, Sonne, Werken und Güterbahnhof, dazu Reisen, Konkurrenten und
/// drei Ebenen darüber. Jemand drückt dort lange alles durcheinander, und nach jedem Abschnitt muss alles stimmen.
/// "ganzes" dauert etwa eine Minute, "ganzes N" spielt N Runden, "ganzes N TEIL" nur einen Teil (spiel, land, kaputt, tempo, dateien).
/// Dahinter passt ein Spielstand: gespielt oder beschädigt wird dann dieser. Bei tempo wird die große Fabrik dort abgelegt und das nächste Mal von dort geladen.
/// </summary>
static class WholeGameTests
{
    public static void Run(Action<string, bool, string> check, int rounds, string? only, string? stand)
    {
        Checker Check = (name, ok, info) => check(name, ok, info);
        if (only is null or "spiel") Soak(Check, rounds, stand);
        if (only is null or "kaputt") Damaged(Check, rounds, stand);
        if (only is "land") Mixed(Check);
        if (only is null or "tempo") Tempo(Check, rounds, stand);
        if (only is null or "dateien") { Files(Check); Languages(Check); }
    }

    // ---- Eine echte Region bauen ----

    const int YardWidth = 66, YardHeight = 62;

    /// <summary>Welt auf einer Karte wie im Spiel, nur mit einem freien Platz für den Werkhof.</summary>
    static World Ground(MapData map, out (int X, int Y) yard)
    {
        var w = new World(map); // erst die Städte, sie sehen sich das Gelände ringsum genau an
        // Der freieste Platz nicht zu weit von der ersten Stadt
        var sum = new int[(map.Width + 1) * (map.Height + 1)];
        for (int y = 0; y < map.Height; y++) for (int x = 0; x < map.Width; x++)
            sum[(y + 1) * (map.Width + 1) + x + 1] = sum[y * (map.Width + 1) + x + 1] + sum[(y + 1) * (map.Width + 1) + x] - sum[y * (map.Width + 1) + x] + (MapData.Buildable(map[x, y]) && map[x, y] is Terrain.Meadow ? 0 : 1);
        int Bad(int x, int y) => sum[(y + YardHeight) * (map.Width + 1) + x + YardWidth] - sum[y * (map.Width + 1) + x + YardWidth] - sum[(y + YardHeight) * (map.Width + 1) + x] + sum[y * (map.Width + 1) + x];
        var best = (X: -1, Y: -1); double least = double.MaxValue; var home = map.Cities[0];
        for (int y = 6; y < map.Height - YardHeight - 6; y += 3) for (int x = 6; x < map.Width - YardWidth - 6; x += 3)
        {
            if (map.Cities.Any(c => c.X < x + YardWidth + 14 && c.X + c.Size > x - 14 && c.Y < y + YardHeight + 14 && c.Y + c.Size > y - 14) || map.Start.X < x + YardWidth + 6 && map.Start.X > x - 6 && map.Start.Y < y + YardHeight + 6 && map.Start.Y > y - 6) continue;
            double score = Bad(x, y) + 3.0 * Math.Sqrt((x - home.X) * (double)(x - home.X) + (y - home.Y) * (double)(y - home.Y));
            if (score < least) (least, best) = (score, (x, y));
        }
        for (int y = best.Y; y < best.Y + YardHeight; y++) for (int x = best.X; x < best.X + YardWidth; x++) if (map[x, y] != Terrain.Road) map[x, y] = Terrain.Meadow;
        yard = best;
        return w;
    }

    static T Set<T>(World w, EntityKind k, int x, int y, Dir d = Dir.East) where T : Entity { if (World.NeedsPiece(k)) w.GivePieces(k, 1); return Put<T>(w, k, x, y, d); }

    /// <summary>
    /// Werkhof: oben eine Kette vom Erz bis zum Windrad mit eigenem Kraftwerk, in der Mitte Stahl für den Güterbahnhof, unten Module, Turm und Speicher.
    /// Gibt zurück, von wo aus Kabel zum Netz müssen.
    /// </summary>
    static List<(int X, int Y)> Works(World w, int ox, int oy)
    {
        void Belts(int x0, int y0, int x1, int y1, Dir d) { for (int x = Math.Min(x0, x1); x <= Math.Max(x0, x1); x++) for (int y = Math.Min(y0, y1); y <= Math.Max(y0, y1); y++) Put<Belt>(w, EntityKind.Belt, ox + x, oy + y, d); }
        void Mine(ItemType t, int x, int y, Dir d) { if (t == ItemType.Coal) w.PutCoal(ox + x, oy + y, 2); else w.PutOre(t, ox + x, oy + y, 2); Put<Miner>(w, EntityKind.Miner, ox + x, oy + y, d); }
        void Poles(params (int, int)[] at) { foreach (var (x, y) in at) Put<Pole>(w, EntityKind.Pole, ox + x, oy + y); }
        // Kohle für das eigene Kraftwerk
        for (int i = 0; i < 6; i++) Mine(ItemType.Coal, 2 + 3 * i, 5, Dir.South);
        Belts(2, 7, 19, 7, Dir.East); var own = Put<Plant>(w, EntityKind.Plant, ox + 20, oy + 6); own.Coal = own.Spec.Capacity; w.CoalMined += own.Coal;
        // Erz, Ofen, Halle
        for (int i = 0; i < 3; i++) Mine(ItemType.IronOre, 2 + 3 * i, 9, Dir.South);
        Belts(2, 11, 15, 11, Dir.East); Mine(ItemType.Coal, 11, 13, Dir.North); Belts(11, 12, 15, 12, Dir.East); // sonst hält das Erz die Kohle auf
        Put<Works>(w, EntityKind.Furnace, ox + 16, oy + 10); Belts(19, 12, 25, 12, Dir.East);
        Put<Works>(w, EntityKind.Hall, ox + 26, oy + 11);
        Mine(ItemType.CopperOre, 22, 16, Dir.East); Belts(24, 15, 24, 17, Dir.North); Belts(24, 14, 25, 14, Dir.East);
        Poles((4, 8), (10, 8), (17, 9), (25, 9), (21, 14), (21, 21), (14, 21), (6, 21), (27, 21), (9, 15), (9, 27));
        // Stahl für den Zug
        for (int i = 0; i < 3; i++) Mine(ItemType.IronOre, 2 + 3 * i, 22, Dir.South);
        Belts(2, 24, 15, 24, Dir.East); Mine(ItemType.Coal, 11, 26, Dir.North); Belts(11, 25, 15, 25, Dir.East);
        Put<Works>(w, EntityKind.Furnace, ox + 16, oy + 23); Belts(19, 25, 27, 25, Dir.East);
        if (w.StateOf(EntityKind.Freight) == BuildState.Free) Put<FreightYard>(w, EntityKind.Freight, ox + 28, oy + 23);
        Belts(21, 23, 21, 27, Dir.South); Put<Crossing>(w, EntityKind.Crossing, ox + 21, oy + 25); Put<Splitter>(w, EntityKind.Splitter, ox + 23, oy + 25); Belts(23, 26, 23, 27, Dir.South); // eine Brücke und ein Splitter, dessen zweiter Ausgang voll läuft
        // Zwei Kacheln Module, Turm mit Speichern und Spiegeln
        for (int t = 0; t < 2; t++)
        {
            for (int i = 0; i < 9; i++) if (i != 4) Set<SunModule>(w, t == 0 ? EntityKind.Module : EntityKind.CrystalModule, ox + 2 + 9 * t + 3 * (i % 3), oy + 34 + 3 * (i / 3));
            Put<Inverter>(w, EntityKind.Inverter, ox + 5 + 9 * t, oy + 37);
        }
        for (int x = 8; x <= 10; x++) w.TryPlace(EntityKind.Cable, ox + x, oy + 38, Dir.East);
        for (int x = 11; x <= 13; x++) w.TryPlace(EntityKind.Cable, ox + x, oy + 38, Dir.East);
        for (int x = 17; x <= 20; x++) w.TryPlace(EntityKind.Cable, ox + x, oy + 38, Dir.East);
        Put<SunTower>(w, EntityKind.SunTower, ox + 45, oy + 52);
        for (int i = 0; i < 3; i++) Put<SandStore>(w, EntityKind.SandStore, ox + 49 + 3 * i, oy + 52);
        Poles((49, 56));
        foreach (var (x, y) in w.AreaSpots(EntityKind.Mirror, ox + 30, oy + 32, ox + 62, oy + 48).Take(40)) Set<Mirror>(w, EntityKind.Mirror, x, y);
        return [(ox + 20, oy + 38), (ox + 58, oy + 53), (ox + 50, oy + 51)];
    }

    /// <summary>Kürzester Weg für ein Kabel von hier zum nächsten Netz, das nicht hier schon hängt.</summary>
    static bool Hook(World w, params (int X, int Y)[] from)
    {
        var before = new Dictionary<int, int>(); var queue = new Queue<int>(); var own = new HashSet<int>();
        void Mine(int x, int y) { if (!w.InBounds(x, y) || w.CableAt(x, y) == null || !own.Add(y * w.Width + x)) return; for (var d = Dir.East; d <= Dir.North; d++) Mine(x + d.Dx(), y + d.Dy()); }
        void Visit(int x, int y, int at) { int k = y * w.Width + x; if (w.InBounds(x, y) && w.Fits(EntityKind.Cable, x, y) && before.TryAdd(k, at)) queue.Enqueue(k); }
        foreach (var (x, y) in from) if (w.CableAt(x, y) != null) { Mine(x, y); } else Visit(x, y, -1);
        foreach (int k in own.ToList()) for (var d = Dir.East; d <= Dir.North; d++) Visit(k % w.Width + d.Dx(), k / w.Width + d.Dy(), -1);
        while (queue.TryDequeue(out int at))
            for (var d = Dir.East; d <= Dir.North; d++)
            {
                int nx = at % w.Width + d.Dx(), ny = at / w.Width + d.Dy();
                if (w.CableAt(nx, ny) == null || own.Contains(ny * w.Width + nx)) { Visit(nx, ny, at); continue; }
                for (int k = at; k >= 0; k = before[k]) w.TryPlace(EntityKind.Cable, k % w.Width, k / w.Width, Dir.East);
                return true;
            }
        return false;
    }

    static Dir Turn(Dir d) => (Dir)(((int)d + 1) & 3);

    /// <summary>Umspannwerk und Masten bis zum Kartenrand, wo eben Platz ist.</summary>
    static bool Line(World w, int nearX, int nearY)
    {
        (int, int)? Spot(EntityKind k, double x, double y, int reach, Func<int, int, bool>? good = null)
        {
            for (int r = 0; r <= reach; r++) for (int i = 0; i < Math.Max(1, 8 * r); i++)
            {
                double a = i * Math.Tau / Math.Max(1, 8 * r); int px = (int)(x + r * Math.Cos(a)), py = (int)(y + r * Math.Sin(a));
                if (w.Fits(k, px, py) && (good == null || good(px, py))) return (px, py);
            }
            return null;
        }
        // Der kürzeste Weg hinaus
        var (side, _) = w.MapEdge(nearX, nearY);
        if (Spot(EntityKind.GridStation, nearX, nearY, 60) is not var (sx, sy)) return false;
        Put<GridStation>(w, EntityKind.GridStation, sx, sy, side); var back = side.Opposite();
        var ends = Enumerable.Range(0, 5).SelectMany(i => new[] { back, Turn(side), Turn(side).Opposite() }.Select(d => (sx + (d.Dx() > 0 ? 5 : d.Dx() < 0 ? -1 : i), sy + (d.Dy() > 0 ? 5 : d.Dy() < 0 ? -1 : i)))).ToArray();
        if (!Hook(w, ends)) return false;
        double x = sx + 2 + 14 * side.Dx(), y = sy + 2 + 14 * side.Dy();
        for (int i = 0; i < 40 && !w.LineComplete; i++)
        {
            if (Spot(EntityKind.GridTower, x, y, 12, (px, py) => w.LineFrom(px, py) != null) is not var (tx, ty)) return false;
            Put<GridTower>(w, EntityKind.GridTower, tx, ty); w.Step();
            (x, y) = (tx + 22 * side.Dx(), ty + 22 * side.Dy());
            x = Math.Clamp(x, 3, w.Width - 5); y = Math.Clamp(y, 3, w.Height - 5);
        }
        return w.LineComplete;
    }

    /// <summary>Alles, was eine Region haben kann. Danach steht die Fabrik und läuft.</summary>
    /// <param name="plants">Kraftwerke mit Minen je Stadt</param>
    static void Fill(World w, MapData map, (int X, int Y)? yard, int plants, int winds)
    {
        var site = new Site(w, map);
        long money = w.Money; w.Money = long.MaxValue / 4;
        w.SecondStageSeen = true;
        var loose = yard is var (ox, oy) ? Works(w, ox, oy) : [];
        foreach (var c in w.Cities)
            for (int i = 0; i < plants; i++)
                if (site.Find(EntityKind.Plant2, 8, Site.Middle(c, true), Site.Middle(c, false), 150, 24) is { } l) { if (site.Build(l) is { } p) site.Connect(p, c); } else break;
        foreach (var c in w.Cities)
            for (int i = 0; i < winds; i++) { site.Raise(i % 3 == 0 ? EntityKind.Turbine2 : EntityKind.Turbine, Site.Middle(c, true), Site.Middle(c, false), 110, 60); if (i % 4 == 0) site.Raise(EntityKind.Battery, Site.Middle(c, true), Site.Middle(c, false)); }
        foreach (var at in loose) if (!Hook(w, at)) throw new Exception("Der Werkhof kommt nicht ans Netz");
        if (w.CitiesBuilt || w.StateOf(EntityKind.GridStation) == BuildState.Free) { var (x, y) = yard is var (px, py) ? (px + YardWidth / 2, py - 12) : (w.City.X + 30, w.City.Y - 12); Line(w, x, y); }
        w.Money = money;
    }

    static void LearnAll(World w)
    {
        for (var t = Tech.SmokeFilters; t <= Tech.Crystals; t++) if (!w.Knows(t)) w.Learn(t);
        while (w.BuiltOf(EntityKind.Turbine) < 10) w.CountBuilt(EntityKind.Turbine);
        w.BlueprintsFree = w.LabsFree = true;
    }

    static World Finished(int seed, Biome biome, int cities, int plants, int winds)
    {
        var map = MapGenerator.Generate(seed, biome, MapSettings.WithCities(cities)); var w = Ground(map, out var yard);
        LearnAll(w);
        w.Money = long.MaxValue / 4; w.CoalMined = MillRules.CoalToUnlock; w.SecondStageSeen = true;
        foreach (var u in Enum.GetValues<Upgrade>()) while (w.TryBuy(u)) { }
        w.HireForTest(4);
        foreach (var c in w.Cities) c.SetSteps(c.MaxSteps);
        w.Realm.RegionDone = true; w.Do(CommandType.RealmOpen, 0);
        w.Money = 0;
        Fill(w, map, yard, plants, winds);
        return w;
    }

    // ---- Ein Spiel, das man genau noch einmal spielen kann ----

    /// <summary>
    /// Eine Welt samt allem, was mit ihr geschah: die Befehle und die Eingriffe des Tests, in der richtigen Reihenfolge. Eingriffe sind reine Funktionen
    /// der Welt, deshalb lässt sich jedes Stück mit einer Kopie nachspielen.
    /// </summary>
    sealed class Game
    {
        public World W; public long Gift;
        public readonly List<Command> Log = new();
        public readonly List<(int At, long Tick, Action<World> Do)> Pokes = new();
        /// <summary>Was in ruhenden Regionen steht und was deren Städte bezahlt haben.</summary>
        public readonly Dictionary<int, (long Worth, long Sold)> Away = new();
        public int Trips, Founded, Visits;

        public Game(World w)
        {
            W = w; w.Log = Log;
            foreach (var r in w.Regions.Idle) { var there = w.Regions.Look(r.Place)!; Away[r.Place] = (ThoroughTests.Worth(there), there.Cities.Sum(c => c.Earned)); }
            Gift = ThoroughTests.Worth(w) + Away.Values.Sum(a => a.Worth) - w.SpentOnBuildings;
        }

        public void Poke(Action<World> act) { Pokes.Add((Log.Count, W.Tick, act)); act(W); }
        public void Give(long money) { Gift += money; Poke(w => w.Money += money); }

        public bool Travel(int place)
        {
            var old = W; bool found = old.Regions.CanFound(place), idle = old.Regions.IsIdle(place); int from = old.Regions.Active;
            var left = (ThoroughTests.Worth(old), old.Cities.Sum(c => c.Earned)); bool empty = from > 0 && old.Untouched;
            Supply(old, place);
            if (old.Do(CommandType.Travel, place) == 0) { if (found || idle) throw new Exception($"Reise nach {place} geht nicht"); return false; }
            W = old.Successor!; Trips++; if (found) Founded++; if (empty) Visits++;
            if (!empty) Away[from] = left;
            Away.Remove(place);
            return true;
        }

        /// <param name="grew">Eben wurde ein Stockwerk fertig, seinen Strom rechnet erst der nächste Schritt mit.</param>
        public string? Broken(bool grew = false)
        {
            string? bad = ThoroughTests.Broken(W, W.Settled && !grew, Gift - Away.Values.Sum(a => a.Worth), Away.Values.Sum(a => a.Sold));
            foreach (var b in W.Realm.Boards)
            {
                bad ??= b.Places[0].TakenMw > b.Places[0].OfferMw ? $"{b.Spec.Name}: Heimat gibt {b.Places[0].TakenMw} von {b.Places[0].OfferMw}" : null;
                for (int c = 0; c < b.Map.Count; c++) if (W.Realm.Depot.InsideOf(b.Spec.Layer, c) is { } parts && (b.StationAt(c) == null || parts.Any(n => n < 0))) bad ??= $"{b.Spec.Name}: Teile auf Feld {c}, dort steht {b.StationAt(c)?.Kind}";
                foreach (var s in b.Stations) if (s.Stock < 0 || s.Level < 1) bad ??= $"{s.Kind} Stufe {s.Level} mit {s.Stock}";
            }
            if (W.ExportKw < 0 || W.ExportKw > W.ExportWantKw) bad ??= $"Fernleitung {W.ExportKw} von {W.ExportWantKw} kW";
            return bad;
        }
    }

    /// <summary>Spielt nach, was in einem Spiel geschah.</summary>
    sealed class Echo(World w, Game g, int log, int poke)
    {
        public World W = w; int _log = log, _poke = poke;
        public void Catch(long until)
        {
            for (; ; W.Step())
            {
                while (true)
                    if (_poke < g.Pokes.Count && g.Pokes[_poke].At == _log && g.Pokes[_poke].Tick == W.Tick) g.Pokes[_poke++].Do(W);
                    else if (_log < g.Log.Count && g.Log[_log].Tick == W.Tick)
                    {
                        var c = g.Log[_log++];
                        if (c.Type == CommandType.Travel) Supply(W, c.A);
                        W.Do(c); if (W.Successor != null) W = W.Successor;
                    }
                    else break;
                if (W.Tick >= until) return;
            }
        }
    }

    static World Copy(string json, World of)
    {
        var w = SaveGame.Read(json); var (a, b) = (w.Player, of.Player);
        (a.MoveX, a.MoveY, a.MineTarget, a.MineProgress) = (b.MoveX, b.MoveY, b.MineTarget, b.MineProgress); // Tasten und die Spitzhacke stehen nicht im Spielstand
        return w;
    }

    /// <summary>Neue Regionen, die schon einmal entstanden sind. Eine zu erzeugen dauert fast eine Sekunde.</summary>
    static readonly Dictionary<(int, string, int), string> Fresh = new();
    static void Supply(World w, int place)
    {
        if (!w.Regions.CanFound(place) || w.Regions.HasReady(place)) return;
        var plan = w.Regions.PlanOf(place)!; var key = (plan.Seed, plan.Biome.Id, plan.CityCount);
        if (Fresh.TryGetValue(key, out var json)) w.Regions.Supply(plan, SaveGame.Read(json));
        else { var made = plan.Build(); Fresh[key] = SaveGame.Write(made); w.Regions.Supply(plan, made); }
    }

    /// <summary>Wo zwei Spielstände zum ersten Mal auseinandergehen.</summary>
    static string Apart(string a, string b)
    {
        static string? Walk(JsonNode? a, JsonNode? b, string at)
        {
            if (a is JsonObject x && b is JsonObject y) { foreach (var (k, v) in x) if (Walk(v, y[k], $"{at}.{k}") is { } bad) return bad; return null; }
            if (a is JsonArray p && b is JsonArray q) { if (p.Count != q.Count) return $"{at}: {p.Count} statt {q.Count} Einträge"; for (int i = 0; i < p.Count; i++) if (Walk(p[i], q[i], $"{at}[{i}]") is { } bad) return bad; return null; }
            string s = a?.ToJsonString() ?? "null", t = b?.ToJsonString() ?? "null";
            return s == t ? null : $"{at}: {(s.Length > 80 ? s[..80] : s)} statt {(t.Length > 80 ? t[..80] : t)}";
        }
        return Walk(JsonNode.Parse(a), JsonNode.Parse(b), "") ?? "nur in dem, was nicht gespeichert wird";
    }

    // ---- Jemand, der alles durcheinander drückt ----

    sealed class Driver(Game g, Random r)
    {
        RealmBot? _bot; RivalTests.Trader? _trader; World? _seen; Board? _board;
        public int Exams, Fights, Deals, Prices;
        public string Style = "preis";
        /// <summary>Wie wild in der Fabrik gebaut und abgerissen wird, von 0 bis 10.</summary>
        public int Mess = 3;

        public void Act()
        {
            var w = g.W; int t = (int)(w.Tick % 100_000);
            if (t % 400 == 0) Jump();
            if (r.Next(10) < Mess && r.Next(3) == 0) ReplayTests.Act(w, r);
            if (r.Next(60) == 0 && w.Do(CommandType.SignContract, r.Next(w.Cities.Count)) == 1) Deals++;
            if (r.Next(3000) == 0) w.Do(CommandType.CancelContract, r.Next(w.Cities.Count));
            if (r.Next(900) == 0) w.Do(CommandType.SetLabs, r.Next(3));
            if (r.Next(900) == 0) w.Do(CommandType.Research, r.Next(ResearchTree.All.Length + 1));
            if (w.FreightYards.Count > 0 && r.Next(60) == 0)
            {
                int yard = r.Next(w.FreightYards.Count), n = r.Next(1, 20); var item = FreightRules.Parts[r.Next(4)].Item;
                g.Poke(x => { var f = x.FreightYards[yard]; for (int i = 0; i < n && f.TryInsert(x, item, f.Dir.Opposite(), 0, 0); i++) x.Made[(int)item]++; });
            }
            if (r.Next(2_000) == 0 && w.Money < 200_000) g.Give(r.Next(50_000_000));
            if (r.Next(4_000) == 0) { long all = w.Money; g.Give(-all); } // plötzlich pleite
            if (w.Realm.Top is { } top)
            {
                if (_seen != w || _board != top) (_seen, _board, _bot, _trader) = (w, top, new(w, top.Spec.Layer), new(w, Style));
                if (t % 100 == 0) _bot!.Act();
                if (t % 100 == 60) _trader!.Act();
                if (r.Next(12) == 0) Market(w);
                if (r.Next(12) == 0) RealmLogicTests.Act(w, r, (Layer)r.Next(3));
                if (r.Next(60) == 0) w.Do(CommandType.RealmOpen, r.Next(3));
                if (r.Next(2_500) == 0 && top.Exam is ExamState.Locked) { var l = top.Spec.Layer; g.Poke(x => Call(x, l)); Exams++; }
                if (top.Exam is ExamState.Ready or ExamState.Failed && r.Next(100) == 0) Exams += w.Do(CommandType.BoardExam, c: (int)top.Spec.Layer);
                if (top.Exam is ExamState.Coming or ExamState.Running && r.Next(600) == 0) { var l = top.Spec.Layer; int on = 20 * r.Next(200, 900); g.Poke(x => x.Realm[l]!.ExamStart -= on); } // sonst dauert sie einen ganzen Tag
                if (r.Next(2_000) == 0)
                {
                    int l = (int)top.Spec.Layer, place = r.Next(top.Places.Count), rival = r.Next(8);
                    g.Poke(x => // jemand kämpft um diesen Ort
                    {
                        var (firm, p) = (x.Realm.Rivals.All[rival], x.Realm.Boards.Last().Places[place]);
                        if (!firm.Competes || firm.Info.Fight == 0 || p.Own || !p.Connected || firm.Shares[l] is not { } share) return;
                        foreach (var other in x.Realm.Rivals.All) if (other.Shares[l] is { } o) o[place] = 0;
                        share[place] = 500_000; firm.Purse = 1_000_000_000; firm.Fights |= 1 << place;
                    });
                }
                if (r.Next(3_000) == 0) { int minutes = r.Next(1, 6); g.Poke(x => { foreach (var b in x.Realm.Boards) foreach (var s in b.Stations) if (s.Spec.IsStore) s.Stock = b.StoreRoom(s) * minutes / 6; }); }
            }
        }

        void Jump()
        {
            var w = g.W; int x = w.StartX, y = w.StartY;
            switch (r.Next(4))
            {
                case 0 when w.Plants.Count > 0: { var p = w.Plants[r.Next(w.Plants.Count)]; (x, y) = (p.X - 2, p.Y); break; }
                case 1: { var c = w.Cities[r.Next(w.Cities.Count)]; (x, y) = (c.X - 3, c.Y - 3); break; }
                case 2 when w.FreightYards.Count > 0: { var f = w.FreightYards[0]; (x, y) = (f.X + r.Next(-25, 12), f.Y + r.Next(-18, 30)); break; }
            }
            double px = Math.Clamp(x + 0.5, 1, w.Width - 1), py = Math.Clamp(y + 0.5, 1, w.Height - 1);
            g.Poke(q => { q.Player.X = q.Player.PrevX = px; q.Player.Y = q.Player.PrevY = py; });
        }

        void Market(World w)
        {
            int l = r.Next(3);
            switch (r.Next(6))
            {
                case 0: case 1: if (w.Realm[(Layer)l] is { } b) Prices += w.Do(CommandType.PlacePrice, r.Next(b.Places.Count), r.Next(-2, 3), c: l); break;
                case 2: w.Do(CommandType.Campaign, r.Next(4), r.Next(4)); break;
                case 3: if (r.Next(10) == 0) w.Do(CommandType.BuyRival, r.Next(8)); break;
                case 4: if (r.Next(5) == 0) w.Do(CommandType.Partner, r.Next(8), r.Next(2)); break;
                default: if (r.Next(20) == 0) w.Do(CommandType.Trade, r.Next(2)); break;
            }
        }
    }

    // ---- Dauerlauf ----

    /// <summary>Die Karten eines anderen Spielstands über dieser Fabrik.</summary>
    internal static World Under(World w, string save)
    {
        var top = JsonSerializer.Deserialize<SaveGame.Data>(StandTests.Text(save))!;
        var x = World.FromData(w.ToData(true) with { Realm = top.Realm, Rivals = top.Rivals });
        foreach (var r in x.Regions.Idle) x.Realm[Layer.Country]!.TakeOver(x.Realm[Layer.Country]!.Places[r.Place]);
        return x;
    }

    /// <summary>Alle Orte dieser Ebene sind auf einmal fertig, und die Prüfung kommt.</summary>
    static void Call(World w, Layer l)
    {
        var b = w.Realm[l]!;
        foreach (var p in b.Places) p.Size = Place.Full;
        (b.Exam, b.MarketReady) = (ExamState.Ready, true);
        b.StartExam();
    }

    /// <summary>Eine Firma mit fertiger Heimat und zwei weiteren Regionen, das Land ist eben erst offen.</summary>
    static World Firm(int seed, int cities = 5, int plants = 9)
    {
        var w = Finished(seed, Biomes.All[seed % Biomes.All.Count], cities, plants, 5);
        w.FinaleDone = true; w.Regions.Finish(); Go(w, 100);
        for (int place = 1; place < 3; place++)
        {
            var plan = w.Regions.PlanOf(place)!; var map = MapGenerator.Generate(plan.Seed, plan.Biome, MapSettings.WithCities(plan.CityCount));
            w.Regions.Supply(plan, World.NewRegion(map, plan.Difficulty));
            if (w.Do(CommandType.Travel, place) == 0) throw new Exception($"Region {place} geht nicht");
            w = w.Successor!;
            foreach (var c in w.Cities) c.SetSteps(c.MaxSteps * (place == 1 ? 100 : 40) / 100);
            Fill(w, map, null, 4, 4);
            if (place == 1) { w.FinaleDone = true; w.Regions.Finish(); }
            Go(w, 1_300);
        }
        w.Do(CommandType.Travel, 0); w = w.Successor!; Go(w, 100);
        return w;
    }

    static void Soak(Checker Check, int rounds, string? stand)
    {
        var clock = Stopwatch.StartNew();
        if (stand != null) { for (int round = 0; round < Math.Max(1, rounds); round++) Play(Check, SaveGame.Read(File.ReadAllText(stand)), 100 + round, 30); return; }
        string? home = null; World land = null!;
        for (int round = int.Parse(Environment.GetEnvironmentVariable("AB") ?? "0"); // AB=8 fängt bei Runde 8 an
             round < Math.Max(3, rounds); round++)
        {
            if (round % 6 == 0 || home == null)
            {
                clock.Restart(); land = Firm(1 + round / 6); home = SaveGame.Write(land);
                Console.WriteLine($"  Firma gebaut in {clock.Elapsed.TotalSeconds:0.0} s: {land.Plants.Count} Kraftwerke, {land.Miners.Count} Minen, {land.Cables.Count} Kabel, Fernleitung {land.LineComplete}, {string.Join(", ", land.Regions.Idle.Select(r => $"{r.Cities} Städte bringen {r.DayMoney} $ am Tag"))}, {home.Length / 1024} KB");
                if (round == 0) { Promise(Check, Under(SaveGame.Read(home), "planet-mitte")); Mixed(Check); }
            }
            clock.Restart();
            var w = SaveGame.Read(home!);
            if (round % 3 == 1) w = Under(w, "ebenen/wueste-2-land-mitte"); else if (round % 3 == 2) w = Under(w, "planet-mitte");
            Play(Check, w, round, rounds == 0 ? 14 : 30);
            Console.WriteLine($"  Runde {round}: {clock.Elapsed.TotalSeconds:0.0} s");
        }
    }

    /// <summary>Was die Fabrik dem Land zusagt, geht auch wirklich hinaus, selbst wenn dünne Kabel bremsen und die Batterien daneben leer sind.</summary>
    static void Promise(Checker Check, World w)
    {
        long sent = 0, got = 0; string worst = ""; int gap = 0;
        for (int t = 0; t < 6_000; t++)
        {
            w.Step();
            if (w.Tick % 20 != 0 || t < 400) continue; // die Fernleitung zieht alle zehn Sekunden nach
            sent += w.ExportKw; got += w.Regions.TakenMw * 1000L;
            if (w.Tick % 200 == 20 && w.ExportWantKw - w.ExportKw > gap) (gap, worst) = (w.ExportWantKw - w.ExportKw, $"in Schritt {w.Tick} {w.ExportKw} von {w.ExportWantKw} kW");
        }
        Check("Das Land bekommt nicht mehr, als die Fabrik hinausschickt", got > 0 && sent * 100 >= got * 98, $"{sent / 1000} MWs hinaus, {got / 1000} angekommen, {worst}");
    }

    /// <summary>
    /// Ein Netz mit Sonne am Umspannwerk, das im Land gefragt ist: neben einem zweiten Netz mit Kohle, und mit Kraftwerken, die nur an der Stadt hängen und
    /// deshalb nie bis zum Umspannwerk kommen. Beides darf nicht zugesagt werden, wenn es nicht hinausgeht.
    /// </summary>
    static void Mixed(Checker Check)
    {
        foreach (bool beside in new[] { true, false })
        {
            var w = SunTests.Park(12, 11, 25_000, start: 20); var c = w.City; c.SetSteps(c.MaxSteps); w.FinaleDone = w.Realm.RegionDone = true; foreach (var s in w.SandStores) s.Stored = beside ? s.Capacity / 2 : 0;
            Put<GridStation>(w, EntityKind.GridStation, 62, 20, Dir.North); Wire(w, 60, 22, 61, 22); Put<GridTower>(w, EntityKind.GridTower, 63, 8);
            c.SetSteps(6);
            if (beside) { Wire(w, 67, 22, 92, 22); for (int i = 0; i < 4; i++) Put<Plant>(w, EntityKind.Plant2, 72 + 5 * i, 23, Dir.North); }
            else for (int i = 0; i < 2; i++) Put<Plant>(w, EntityKind.Plant2, c.X + 4 * i, c.Y - 4, Dir.South); // Wand an Wand mit der Stadt, ohne Kabel
            for (int i = 0; i < 64; i++) { int x = 2 + 3 * (i % 16), y = 86 - 3 * (i / 16); w.PutCoal(x, y, 2); Put<Miner>(w, EntityKind.Miner, x, y).OwnPower = true; } // damit die Kohle auf Dauer zählt, geschaufelt wird sie von Hand
            w.Do(CommandType.RealmOpen, 0); w = Under(w, "planet-mitte");
            int late = 0, windows = 0, dark = 0; long sent = 0, got = 0; string worst = "";
            for (int t = 0; t < World.DayTicks; t++)
            {
                foreach (var p in w.Plants) p.Coal = p.Spec.Capacity;
                w.Step(); if (t < 400) continue;
                if (!w.City.FullyLit) dark++;
                sent += w.ExportKw; got += w.Regions.TakenMw * 1000;
                if (w.Tick % 200 != 180) continue;
                windows++; if (w.ExportWantKw > w.ExportKw * 1.02 + 2_000 && ++late > 0) worst = $"um {w.DayTick * 24 / World.DayTicks} Uhr {w.ExportKw} von {w.ExportWantKw} kW, zugesagt {w.ExportNowKw}";
            }
            Check(beside ? "Neben einem Netz mit Kohle gibt der Solarpark, was er Tag und Nacht übrig hat, und verspricht nicht mehr" : "Was nur an der Stadt hängt, wird dem Land nicht versprochen", got > 0 && dark <= 20 && late <= windows / 20 && got <= sent * 103 / 100 && (!beside || sent / (World.DayTicks - 400) > 170_000), $"{dark} Schritte dunkel, {late} von {windows} mal zu wenig, {sent / 20_000} MWs hinaus, {got / 20_000} angekommen, {worst}");
        }
    }

    static void Play(Checker Check, World start, int seed, int parts)
    {
        var r = new Random(seed); string name = $"Spiel {seed}";
        var g = new Game(start); g.Give(5_000_000);
        string first = SaveGame.Write(g.W); var whole = new Echo(Copy(first, g.W), g, g.Log.Count, g.Pokes.Count);
        var driver = new Driver(g, r) { Style = new[] { "preis", "alles", "bund", "kauf" }[(seed + seed / 4) % 4], Mess = seed % 3 * 3 + 1 };
        var seen = new SortedSet<string>(); // was alles vorkam
        string? bad = null, apart = null; long sent = 0, got = 0; int sections = 0, away = 0, late = 0;
        for (int part = 0; part < parts && bad == null && apart == null; part++)
        {
            string text = SaveGame.Write(g.W); var copy = Copy(text, g.W);
            if (SaveGame.Write(copy) is var again && again != text) { apart = $"Abschnitt {part}, gleich nach dem Laden: {Apart(again, text)}"; break; }
            var echo = new Echo(copy, g, g.Log.Count, g.Pokes.Count);
            int length = 100 * r.Next(3, 12), leave = r.Next(3) == 0 ? r.Next(length) : -1;
            for (int i = 0; i < length && bad == null; i++)
            {
                if (i == leave) Go();
                driver.Act(); int floors = g.W.Cities.Sum(c => c.Steps); g.W.Step();
                if (g.W.Tick % 100 == 10) bad ??= g.Broken(floors != g.W.Cities.Sum(c => c.Steps));
                if (g.W.Tick % 20 != 0) continue;
                foreach (var b in g.W.Realm.Boards) if (b.Exam > ExamState.Ready) seen.Add($"{b.Spec.Name} {b.Exam}");
                foreach (var x in g.W.Realm.Rivals.All) { if (x.Fights != 0) seen.Add("Preiskampf"); if (x.State > RivalState.Active) seen.Add(x.State.ToString()); }
                if (g.W.Realm[Layer.Country] is { } c) { sent += g.W.ExportKw; got += g.W.Regions.TakenMw * 1000L; }
                if (g.W.Tick % 200 == 180) // Fällt etwas aus, darf es kurz fehlen. Danach muss das Land wissen, dass weniger kommt
                {
                    late = g.W.ExportWantKw > g.W.ExportKw * 1.05 + 2_000 ? late + 1 : 0;
                    if (late == 4) bad ??= $"seit 40 Sekunden gehen nur {g.W.ExportKw} von {g.W.ExportWantKw} kW hinaus, zugesagt sind {g.W.ExportNowKw}";
                }
                if (i % 200 == 199 || i == length - 1)
                {
                    echo.Catch(g.W.Tick);
                    if (echo.W.Checksum() != g.W.Checksum()) { apart = $"Abschnitt {part}, nach {i} Schritten, Region {g.W.Regions.Active}: {Apart(SaveGame.Write(echo.W), SaveGame.Write(g.W))}"; break; }
                }
            }
            sections++; if (g.W.Regions.Active > 0) away++;
            if (part % 4 == 3 || part == parts - 1)
            {
                whole.Catch(g.W.Tick);
                if (whole.W.Checksum() != g.W.Checksum()) apart ??= $"von Anfang an nachgespielt, Abschnitt {part}: {Apart(SaveGame.Write(whole.W), SaveGame.Write(g.W))}";
            }
        }
        var e = g.W;
        string info = $"{e.Tick} Schritte, {g.Log.Count} Befehle, {g.Trips} Reisen ({g.Founded} neu, {g.Visits} nur Besuch), {e.Regions.Idle.Count} ruhen, {away} Abschnitte weg, Prüfungen {driver.Exams}, Preise {driver.Prices}, Verträge {driver.Deals}, Karten {string.Join(" ", e.Realm.Boards.Select(b => $"{b.Stations.Count}/{b.Lines.Count}/{b.Exam}"))}, Lager {e.Realm.Depot.Value}, Geld {e.Money}, Ausfuhr {sent / 1000} von {got / 1000} MWs, {string.Join(", ", seen)}";
        Console.WriteLine($"    {info}");
        Check($"{name}: geladen und nachgespielt bleibt alles gleich ({sections} Abschnitte)", apart == null, apart ?? "");
        Check($"{name}: Geld, Teile und Strom stimmen immer", bad == null, $"{bad} (Schritt {e.Tick}, Region {e.Regions.Active})");

        // Hin, zurück oder ganz neu, manchmal mehrmals hintereinander
        void Go()
        {
            for (int n = r.Next(3) == 0 ? 3 : 1; n > 0; n--)
            {
                var goals = g.W.Realm.MapOf(Layer.Country).Places.Select((_, i) => i).Where(g.W.Regions.CanTravel).ToList();
                if (goals.Count == 0) return;
                var old = goals.Where(g.W.Regions.IsIdle).ToList(); // öfter dorthin, wo schon etwas steht
                g.Travel(old.Count > 0 && r.Next(5) > 1 ? old[r.Next(old.Count)] : goals[r.Next(goals.Count)]);
            }
        }
    }

    // ---- Beschädigte Spielstände ----

    /// <summary>Kleine Karte, auf der alles einmal steht: Kohle, Werke, Wind, Sonne, Labor, Mühle, Bahnhof, Umspannwerk, Aufträge, ein Vertrag, das Land und eine ruhende Region.</summary>
    static World Small()
    {
        var w = Ready(width: 200); w.FinaleDone = true; w.Regions.Finish(); LearnAll(w); w.HireForTest(3);
        w.Do(CommandType.RealmOpen, 0); w.Money = 1_000_000_000;
        int place = w.Realm.MapOf(Layer.Country).Places.Select((_, i) => i).First(w.Regions.CanFound);
        Supply(w, place); w = RegionTests.Travel(w, place);
        w.GivePieces(EntityKind.Turbine, 2);
        foreach (var k in new[] { EntityKind.Pole, EntityKind.Belt, EntityKind.Miner, EntityKind.Plant, EntityKind.Freight, EntityKind.Turbine })
            for (int i = 0, n = 0; i < 99 && n < 2; i++) if (w.TryPlace(k, w.StartX + 6 * (i % 9) - 25, w.StartY + 6 * (i / 9) - 25, Dir.East)) n++;
        Go(w, 600); w = Under(RegionTests.Travel(w, 0), "ebenen/wueste-2-land-mitte");
        foreach (var at in Works(w, 112, 8)) if (!Hook(w, at)) throw new Exception("Der Werkhof kommt nicht ans Netz");
        var p = w.Plants[0]; Put<Pole>(w, EntityKind.Pole, p.X - 1, p.Y + 3); Put<Lab>(w, EntityKind.Lab, p.X - 5, p.Y + 1); Put<Mill>(w, EntityKind.Mill, p.X - 5, p.Y + 6);
        Set<Turbine>(w, EntityKind.Turbine2, 100, 40); Set<Battery>(w, EntityKind.Battery, 96, 40).Stored = 5_000; Hook(w, (98, 41), (99, 41), (99, 40));
        w.Do(CommandType.SaveBlueprint, 30 * w.Width + 9, 40 * w.Width + 13);
        Go(w, 1_000, () => { foreach (var q in w.Plants.Take(3)) { q.Coal = q.Spec.Capacity; q.Endless = true; } for (int i = 0; i < 2; i++) w.Do(CommandType.SignContract, i); });
        w.Player.X = 20; w.Player.Y = 50; w.Do(CommandType.Plan, 26, 54, EntityKind.Plant2); w.Do(CommandType.Plan, 16, 46, EntityKind.Furnace); w.Do(CommandType.Remove, 11, 27);
        Go(w, 30);
        return w;
    }

    static readonly string[] Bad = ["null", "-1", "7", "2000000000", "-9000000000000000", "9000000000000000000", "\"x\"", "[]", "kurz", "lang", "weg", "tausch"];

    /// <summary>Alle Stellen eines Spielstands, gleichartige zusammengefasst. Von Karten nur der Text als Ganzes.</summary>
    static SortedDictionary<string, List<string[]>> Fields(JsonNode all)
    {
        var found = new SortedDictionary<string, List<string[]>>(StringComparer.Ordinal);
        void Walk(JsonNode? node, string[] at, string kind)
        {
            if (at.Length > 0) { if (!found.TryGetValue(kind, out var list)) found[kind] = list = new(); list.Add(at); }
            if (node is JsonObject o) foreach (var (key, value) in o) Walk(value, [.. at, key], $"{kind}.{key}");
            else if (node is JsonArray a) for (int i = 0; i < a.Count; i++) Walk(a[i], [.. at, i.ToString()], a.Count < 12 && a.All(x => x is JsonValue) ? $"{kind}[{i}]" : kind + "[]"); // kurze Zahlenlisten haben je Platz eine eigene Bedeutung
        }
        Walk(all, [], "");
        return found;
    }

    /// <summary>Ein Spielstand, in dem genau diese Stelle kaputt ist. Null, wenn das hier keinen Sinn ergibt.</summary>
    static string? Harm(string json, string[] path, string what, Func<JsonNode, JsonNode>? inner = null, Action<JsonNode, JsonNode>? put = null)
    {
        var all = JsonNode.Parse(json)!; var root = inner == null ? all : inner(all); var at = root;
        foreach (string p in path[..^1]) at = at is JsonArray l ? l[int.Parse(p)]! : at[p]!;
        string last = path[^1]; var old = at is JsonArray x ? x[int.Parse(last)] : at[last];
        void Put(JsonNode? value) { if (at is JsonArray l) l[int.Parse(last)] = value; else at[last] = value; }
        switch (what)
        {
            case "kurz": if (old is JsonArray { Count: > 0 } list) list.RemoveAt(list.Count - 1); else if (old is JsonValue t && t.TryGetValue(out string? text) && text.Length > 1) Put(text[..(text.Length / 2)]); else return null; break;
            case "lang": if (old is JsonArray { Count: > 0 } more) more.Add(more[^1]?.DeepClone()); else if (old is JsonValue v && v.TryGetValue(out string? word)) Put(word + word); else return null; break;
            case "weg": if (at is JsonObject o) o.Remove(last); else return null; break;
            case "tausch": // mit dem Nachbarn vertauscht
                if (at is JsonArray row) { int i = int.Parse(last), n = (i + 1) % row.Count; if (n == i) return null; var next = row[n]?.DeepClone(); row[n] = old?.DeepClone(); row[i] = next; }
                else { var keys = ((JsonObject)at).Select(e => e.Key).ToArray(); string other = keys[(Array.IndexOf(keys, last) + 1) % keys.Length]; if (other == last) return null; var next = at[other]?.DeepClone(); at[other] = old?.DeepClone(); at[last] = next; }
                break;
            default: if (old is JsonArray or JsonObject && what is not ("null" or "[]")) return null; Put(JsonNode.Parse(what)); break;
        }
        put?.Invoke(all, root);
        return all.ToJsonString();
    }

    /// <summary>Lädt und spielt ein Stück. "nein" = beim Laden abgelehnt, "gut" = läuft, sonst was schiefging. Bleibt es hängen, sagt es auch das.</summary>
    static string Survives(string text, bool travel)
    {
        string result = "hängt"; World? w = null;
        var thread = new Thread(() =>
        {
            long Used() => (GC.GetAllocatedBytesForCurrentThread() - text.Length * 20L) >> 20; // MB
            try { w = SaveGame.Read(text); } catch (Exception e) when (e is not OutOfMemoryException) { result = Used() > 500 ? $"braucht {Used()} MB, bevor es ablehnt" : "nein"; return; }
            if (Used() > 500) { result = $"braucht {Used()} MB beim Laden"; return; }
            try
            {
                for (int i = 0; i < 260; i++) w.Step();
                foreach (var b in w.Realm.Boards) b.Outlook();
                w.History.Read("geld.stand", 1); _ = w.Station is null ? 0 : w.LineWay().Count;
                foreach (var c in w.Cities) _ = w.PlanOf(c);
                w.Do(CommandType.PlaceBlueprint, 30, 50, c: 0); w.Do(CommandType.SetLabs, 1); w.Do(CommandType.Research, 1); w.Do(CommandType.BuyHelper); w.Do(CommandType.BuyUpgrade, 1); w.Do(CommandType.Plan, 18, 52, EntityKind.Miner);
                SaveGame.Read(SaveGame.Write(w));
                if (travel)
                    foreach (var place in w.Regions.Idle.Select(r => r.Place).Append(w.Regions.Active).ToArray())
                    {
                        try { w.Regions.Look(place); } catch { } // das Fenster zeigt dann kein Bild
                        if (w.Do(CommandType.Travel, place) == 1) w = w.Successor!;
                        for (int i = 0; i < 130; i++) w.Step();
                    }
                for (int i = 0; i < 100; i++) w.Step();
                SaveGame.Read(SaveGame.Write(w));
                result = "gut";
            }
            catch (Exception e) { result = $"{e.GetType().Name} {string.Join(" < ", (e.StackTrace ?? "").Split('\n').Take(3).Select(l => l.Trim().Split(" in /").First().Replace("at Fabrik.Sim.", "")))}"; }
        }, 8 << 20) { IsBackground = true };
        thread.Start();
        if (!thread.Join(20_000)) { Hanging++; return $"hängt bei {w?.Tick}"; }
        return result;
    }
    static int Hanging;

    static void Damaged(Checker Check, int rounds, string? stand)
    {
        var clock = Stopwatch.StartNew(); string json = SaveGame.Write(Small()); var r = new Random(rounds);
        Console.WriteLine($"  Kleine Firma in {clock.Elapsed.TotalSeconds:0.0} s, {json.Length / 1024} KB, unbeschädigt: {Survives(json, true)}");
        {   // Gehilfen fliegen auch über den Rand der Karte hinaus, das ist kein Schaden
            var w = SaveGame.Read(json); bool sent = true; string message = "";
            try
            {
                foreach (var (x, y) in new[] { (0.3, 0.3), (w.Width - 0.3, w.Height - 0.3) })
                {
                    (w.Player.X, w.Player.Y) = (x, y); Go(w, 200); SaveGame.Read(SaveGame.Write(w)); // sie schweben um die Figur
                    sent &= w.Do(CommandType.SendHelpers, (int)(x < 1 ? -8_000 : (w.Width + 8) * 1000), (int)(y * 1000)) == 1; Go(w, 400); SaveGame.Read(SaveGame.Write(w));
                }
            }
            catch (InvalidDataException e) { message = e.Message; }
            Check("Gehilfen neben der Karte stören das Laden nicht", sent && message == "" && w.Helpers.Any(h => h.X > w.Width + 5), message);
        }
        {   // Kurven sind nur Anzeige. Sind sie kaputt, fangen sie neu an, das Spiel geht weiter
            var all = JsonNode.Parse(json)!; string values = (string)all["History"]!["Values"]!; all["History"]!["Values"] = values[..(values.Length / 2)] + "AAAA";
            World? w = null; try { w = SaveGame.Read(all.ToJsonString()); } catch { }
            Check("Kaputte Verläufe kosten nicht den Spielstand", w != null && w.Checksum() == SaveGame.Read(json).Checksum() && w.History.Seconds == w.History.Since && w.History.Seconds == w.Tick / 20);
            foreach (var (what, value) in new (string, JsonNode)[] { ("HelperLevel", 7), ("Levels", new JsonArray(2_000_000_000, 0, 0, 0, 0, 0, 0, 0)), ("Tick", -9_000_000_000_000_000), ("Height", 2_000_000_000) })
            {
                all = JsonNode.Parse(json)!; (what == "Height" ? all["Cities"]![0]!["Layout"]! : all)[what] = value; string message = ""; // ein riesiger Grundriss nähme sich mehrere GB
                try { SaveGame.Read(all.ToJsonString()); } catch (Exception e) { message = $"{e.GetType().Name}: {e.Message}"; }
                Check($"Unsinn in {what} fällt beim Laden mit klarer Meldung auf", message.StartsWith("InvalidDataException"), message);
            }
        }
        var seen = new System.Collections.Concurrent.ConcurrentDictionary<string, string>(); int tries = 0, refused = 0, fine = 0;
        void All(string name, SortedDictionary<string, List<string[]>> fields, Func<string[], string, string?> harm, bool travel, int seconds)
        {
            var jobs = fields.SelectMany(f => Bad.Select(b => (f.Key, Path: f.Value[r.Next(f.Value.Count)], b))).ToArray(); r.Shuffle(jobs);
            var until = Stopwatch.StartNew(); int done = 0;
            Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = 2 }, j =>
            {
                if (Hanging > 6 || rounds == 0 && until.ElapsedMilliseconds > seconds * 1000) return;
                if (harm(j.Path, j.b) is not { } text) return;
                if (Environment.GetEnvironmentVariable("LAUT") != null) Console.WriteLine($"  > {name}{j.Key} = {j.b}"); // sonst weiß man nach einem Absturz nicht, was es war
                string how = Survives(text, travel); Interlocked.Increment(ref tries); Interlocked.Increment(ref done);
                if (how == "nein") Interlocked.Increment(ref refused); else if (how == "gut") Interlocked.Increment(ref fine);
                else if (seen.TryAdd($"{name}{j.Key} = {j.b}", how) && rounds > 0) Console.WriteLine($"       {name}{j.Key} = {j.b}: {how}");
            });
            Console.WriteLine($"  {name}: {fields.Count} verschiedene Stellen, {done} Versuche in {until.Elapsed.TotalSeconds:0} s");
        }
        if (stand != null) json = File.ReadAllText(stand); // ein echter Spielstand statt der kleinen Firma
        var home = JsonNode.Parse(json)!; var top = Fields(home);
        foreach (string k in top.Keys.Where(k => k.StartsWith(".Realm.Boards") || k.StartsWith(".Rivals")).ToArray()) top.Remove(k); // die prüft "robust"
        All("Firma", top, (path, what) => Harm(json, path, what), true, 8);
        // In der eingepackten Region
        string packed = home["Regions"]?["Idle"] is JsonArray { Count: > 0 } idle ? (string)idle[0]!["Packed"]! : Zip("{}");
        var inside = JsonNode.Parse(Unzip(packed))!; string there = inside.ToJsonString();
        All("Ruhend", Fields(inside), (path, what) =>
        {
            if (Harm(there, path, what) is not { } text) return null;
            var all = JsonNode.Parse(json)!; all["Regions"]!["Idle"]![0]!["Packed"] = Zip(text); return all.ToJsonString();
        }, true, 5);
        {   // Rohre, Pumpen, Raffinerie und Einpresssonde stehen auf ihrer eigenen kleinen Karte, dazu ein Auftrag und ein Bauplan mit Rohren
            var w = OilTests.Works(coker: true, inject: true); w.BlueprintsFree = true; w.Step();
            var pipe = w.Pipes[w.Pipes.Count / 2]; w.Do(CommandType.SaveBlueprint, (pipe.Y - 4) * w.Width + pipe.X - 4, (pipe.Y + 4) * w.Width + pipe.X + 4);
            w.Money = 1_000_000; (w.Player.X, w.Player.Y) = (30, 70); foreach (int x in new[] { 14, 15, 16 }) w.Do(CommandType.Plan, x, 60, EntityKind.Pipe); // zu weit weg, das bleibt ein Auftrag
            JunctionTests.Knot(w); for (int t = 0; t < 60; t++) w.Step();
            string text = SaveGame.Write(w); var fields = Fields(JsonNode.Parse(text)!);
            foreach (string k in fields.Keys.Where(k => !k.StartsWith(".Energies.Oil") && !k.StartsWith(".Junctions") && !k.StartsWith(".Orders") && !k.StartsWith(".Blueprints")).ToArray()) fields.Remove(k);
            Console.WriteLine($"  Ölfirma mit {w.Pipes.Count} Rohren, {w.Orders.Count} Aufträgen, {w.Blueprints.Count} Bauplänen, unbeschädigt: {Survives(text, false)}");
            Check("Eine Ölfirma lädt, auch mit Rohren in Aufträgen und Bauplänen", w.Orders.Count == 3 && w.Blueprints.Count == 1 && Survives(text, false) == "gut");
            All("Öl", fields, (path, what) => Harm(text, path, what), false, 6);
        }
        foreach (string old in new[] { "drei-staedte", "fabrik" })
        {
            string text = StandTests.Text(old); var fields = Fields(JsonNode.Parse(text)!);
            All(old, fields, (path, what) => Harm(text, path, what), false, 2);
        }
        if (rounds == 0) foreach (var (what, how) in seen.OrderBy(x => x.Value).ThenBy(x => x.Key)) Console.WriteLine($"       {what}: {how}");
        Check("Beschädigte Spielstände fallen beim Laden auf, nie später im Spiel, und nichts bleibt hängen", seen.IsEmpty && tries > 30, $"{tries} Versuche, {refused} abgelehnt, {fine} spielbar, {seen.Count} schlimm");
    }

    static string Unzip(string packed) { using var zip = new System.IO.Compression.GZipStream(new MemoryStream(Convert.FromBase64String(packed)), System.IO.Compression.CompressionMode.Decompress); return new StreamReader(zip).ReadToEnd(); }
    static string Zip(string text)
    {
        using var to = new MemoryStream(); using (var zip = new System.IO.Compression.GZipStream(to, System.IO.Compression.CompressionLevel.Fastest, true)) zip.Write(System.Text.Encoding.UTF8.GetBytes(text));
        return Convert.ToBase64String(to.ToArray());
    }

    // ---- Was auf Windows anders ist ----

    static string? Root() { for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent) if (File.Exists(Path.Combine(d.FullName, "project.godot"))) return d.FullName; return null; }

    /// <summary>Pfade im Code gegen die echten Dateien: Windows sieht über Groß und Klein hinweg, das gepackte Spiel nicht. Bilder liest das Spiel selbst, ohne "keep" fehlen sie im fertigen Spiel.</summary>
    static void Files(Checker Check)
    {
        if (Root() is not { } root) { Check("Dateien des Spiels liegen neben den Tests", false, AppContext.BaseDirectory); return; }
        var files = Directory.EnumerateFiles(Path.Combine(root, "game"), "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(root, f).Replace('\\', '/')).Append("main.tscn").ToList();
        var exact = files.ToHashSet(StringComparer.Ordinal); var bad = new List<string>(); int links = 0, names = 0;
        foreach (var f in files)
        {
            string name = f.Split('/')[^1];
            if (f.Any(c => c > 126 || c < 33 || "<>:\"|?*\\".Contains(c)) || name.EndsWith('.') || name.Split('.')[0].ToLowerInvariant() is "con" or "aux" or "nul" or "prn") bad.Add($"{f}: Name geht nicht überall");
            if (Path.GetExtension(f) is ".png" or ".ttf" or ".ogg" && (!exact.Contains(f + ".import") || !File.ReadAllText(Path.Combine(root, f + ".import")).Contains("importer=\"keep\""))) bad.Add($"{f} hat keinen Import mit keep");
        }
        foreach (var twice in files.GroupBy(f => f, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1)) bad.Add($"{twice.Key} gibt es zweimal, nur anders geschrieben");
        var byName = files.Where(f => !f.EndsWith(".cs") && !f.EndsWith(".import") && !f.EndsWith(".uid")).Select(f => Path.GetFileName(f)).SelectMany(n => new[] { n, Path.GetFileNameWithoutExtension(n) }).Distinct().ToLookup(n => n, StringComparer.OrdinalIgnoreCase);
        foreach (var f in files.Where(f => Path.GetExtension(f) is ".cs" or ".tscn" or ".gdshader" or ".gdshaderinc"))
        {
            string text = File.ReadAllText(Path.Combine(root, f));
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text, "\"(res://)?([A-Za-z0-9_./]+)\""))
            {
                string at = m.Groups[2].Value;
                if (m.Groups[1].Success) { links++; if (at.EndsWith('/') ? !files.Exists(x => x.StartsWith(at, StringComparison.Ordinal)) : !exact.Contains(at)) bad.Add($"{f}: res://{at} gibt es nicht"); continue; }
                string last = at.Split('/')[^1];
                if (last.Length > 3 && last == last.ToLowerInvariant() && byName[last].Any()) { names++; if (!byName[last].Contains(last)) bad.Add($"{f}: {at} heißt {byName[last].First()}"); }
            }
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text, @"(UiTheme\.Picture|UiTheme\.Gray|UiTheme\.Black)\(""([^""{}]+)""")) if (!exact.Contains($"game/ui/{m.Groups[2].Value}.png")) bad.Add($"{f}: Bild {m.Groups[2].Value} fehlt");
        }
        // Zahlen mit Komma liest nur, wer die Sprache dazusagt
        foreach (var f in files.Where(f => f.EndsWith(".cs")).Concat(Directory.EnumerateFiles(Path.Combine(root, "sim"), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")).Select(f => Path.GetRelativePath(root, f))))
            foreach (var line in File.ReadLines(Path.Combine(root, f)))
                if (System.Text.RegularExpressions.Regex.IsMatch(line, @"\b(double|float|decimal|DateTime)\.(Try)?Parse\(") && !line.Contains("InvariantCulture") || line.Contains(".ToLower()") || line.Contains(".ToUpper()")) bad.Add($"{f}: {line.Trim()[..Math.Min(80, line.Trim().Length)]}");
        Check("Dateien: jeder Pfad im Code stimmt genau, jedes Bild kommt mit", bad.Count == 0 && links > 8 && names > 100, $"{files.Count} Dateien, {links} Pfade, {names} Namen{string.Concat(bad.Take(12).Select(b => "\n       " + b))}");
    }

    /// <summary>Der Spielstand sieht in jeder Sprache gleich aus.</summary>
    static void Languages(Checker Check)
    {
        var w = Ready(); w.Player.X = 12.75; w.Do(CommandType.Walk, -1, -1); w.Do(CommandType.Mine, -3, 5); Go(w, 50);
        string json = SaveGame.Write(w); ulong sum = w.Checksum(); var bad = new List<string>(); var mine = System.Globalization.CultureInfo.CurrentCulture;
        foreach (string name in new[] { "de-DE", "sv-SE", "tr-TR", "ar-SA", "fa-IR", "hi-IN" })
        {
            System.Globalization.CultureInfo.CurrentCulture = new(name);
            var copy = Copy(json, w); if (SaveGame.Write(copy) != json) bad.Add($"{name}: Spielstand"); if (copy.Checksum() != sum) bad.Add($"{name}: Prüfwert");
        }
        System.Globalization.CultureInfo.CurrentCulture = mine;
        Check("Spielstand und Prüfwert sind in jeder Sprache gleich", bad.Count == 0, string.Join(", ", bad));
    }

    // ---- Tempo ----

    /// <summary>Zwei fertige Regionen, die große davon aktiv, darüber drei Karten mit je 220 Bauwerken.</summary>
    static World Full()
    {
        var w = Firm(2, 10, 6); w = Under(w, "planet-mitte"); w.Money = long.MaxValue / 8;
        foreach (var t in RealmTree.All) w.Realm.Research.Learn(t.Tech);
        var r = new Random(4);
        foreach (var b in w.Realm.Boards.ToArray()) for (int i = 0; i < 4_000 && b.Stations.Count < 220; i++) if (r.Next(3) > 0) RealmLogicTests.Act(w, r, b.Spec.Layer); else foreach (var s in b.Stations) if (r.Next(200) == 0) w.Do(CommandType.BoardUpgrade, s.Cell, c: (int)b.Spec.Layer);
        Go(w, 400); return w;
    }

    static void Tempo(Checker Check, int rounds, string? stand)
    {
        var w = stand != null && File.Exists(stand) ? SaveGame.Read(File.ReadAllText(stand)) : Full(); string json = SaveGame.Write(w);
        if (stand != null) File.WriteAllText(stand, json); // zum Nachmessen
        // Jeden Schritt mehrmals rechnen und den schnellsten nehmen, sonst misst man die anderen Programme mit
        const int Ticks = 4_000; int times = 4 + rounds; var best = new double[Ticks]; Array.Fill(best, double.MaxValue); long garbage = 0;
        for (int n = 0; n < times || n < 30 && best.Max() > 12; n++)
        {
            var x = SaveGame.Read(json); GC.Collect(); garbage = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < Ticks; i++) { long t = Stopwatch.GetTimestamp(); x.Step(); best[i] = Math.Min(best[i], Stopwatch.GetElapsedTime(t).TotalMilliseconds); }
            garbage = GC.GetAllocatedBytesForCurrentThread() - garbage;
        }
        double Least(Action act, int times) { double least = double.MaxValue; for (int i = 0; i < times; i++) { long t = Stopwatch.GetTimestamp(); act(); least = Math.Min(least, Stopwatch.GetElapsedTime(t).TotalMilliseconds); } return least; }
        double save = Least(() => SaveGame.Write(w), 12), load = Least(() => SaveGame.Read(json), 6), mean = best.Average(); int worst = Array.IndexOf(best, best.Max());
        Console.WriteLine($"  {w.Cities.Count} Städte, {w.Plants.Count} Kraftwerke, {w.Miners.Count} Minen, {w.Cables.Count} Kabel, {w.Regions.Idle.Count} ruhen, Karten {string.Join(" ", w.Realm.Boards.Select(b => $"{b.Stations.Count}/{b.Lines.Count}"))}, {json.Length / 1024} KB; teuerste Schritte {string.Join(" ", best.Select((ms, i) => (ms, i)).OrderByDescending(p => p.ms).Take(10).Select(p => $"{(p.i + w.Tick + 1) % 24_000}:{p.ms:0.0}"))}");
        var (every, second) = (best.Where((_, i) => (i + w.Tick + 1) % 20 != 0).Average(), best.Where((_, i) => (i + w.Tick + 1) % 20 == 0).Average());
        Check("Tempo: ein Schritt mit großer Fabrik und drei vollen Ebenen", mean <= 1 && best[worst] <= 12, $"im Mittel {mean:0.00} ms (je Sekunde einmal {second:0.0} ms, sonst {every:0.00}), höchstens {best[worst]:0.0} ms");
        Check("Tempo: Rechnen macht kaum Müll, sonst ruckelt das Aufräumen", garbage / Ticks < 20_000, $"{garbage / Ticks / 1000.0:0.0} KB je Schritt");
        // Bauen rechnet Netze und Wege neu, das darf man auch nicht merken: jeder Befehl mit dem teuersten Schritt der Sekunde danach
        var acts = new Dictionary<string, (double Ms, double Step)>();
        void Measure(string what, Action<World> act)
        {
            double ms = double.MaxValue, step = double.MaxValue;
            for (int n = 0; n < Math.Min(times, 6) - 1; n++)
            {
                var x = SaveGame.Read(json); Go(x, 3); long t = Stopwatch.GetTimestamp(); act(x); ms = Math.Min(ms, Stopwatch.GetElapsedTime(t).TotalMilliseconds); // nicht gleich nach dem Laden, da rechnet es ohnehin alles neu
                double most = 0; for (int i = 0; i < 21; i++) { t = Stopwatch.GetTimestamp(); x.Step(); most = Math.Max(most, Stopwatch.GetElapsedTime(t).TotalMilliseconds); }
                step = Math.Min(step, most);
            }
            var old = acts.GetValueOrDefault(what); acts[what] = (Math.Max(old.Ms, ms), Math.Max(old.Step, step));
        }
        Measure("nichts", _ => { });
        for (int i = 0; i < 15 + rounds * 10; i++)
        {
            var x = SaveGame.Read(json); Go(x, 3); x.Log = new(); var dice = new Random(i);
            for (int n = 0; n < 40 && x.Log.Count == 0; n++) if (i % 5 < 2) ReplayTests.Act(x, dice); else RealmLogicTests.Act(x, dice, (Layer)(i % 5 - 2));
            if (x.Log.Count > 0) { var c = x.Log[0]; Measure($"{c.Type}{(c.Kind != 0 ? $" {c.Kind}" : "")}", y => y.Do(c)); }
        }
        foreach (var kind in new[] { EntityKind.Cable, EntityKind.Pole, EntityKind.Belt, EntityKind.Miner, EntityKind.Plant2 }) // was die Gehilfen gerade fertig bauen, mitten im Netz
        {
            var near = w.Cables.Skip(w.Cables.Count / 2).SelectMany(c => new[] { (c.X + 1, c.Y), (c.X, c.Y + 1), (c.X - 1, c.Y), (c.X + 2, c.Y), (c.X, c.Y + 2) }).FirstOrDefault(c => w.CanPlace(kind, c.Item1, c.Item2), (-1, -1));
            if (near.Item1 >= 0) Measure($"{kind} fertig", y => { if (!y.TryPlace(kind, near.Item1, near.Item2, Dir.East)) throw new Exception($"{kind} passt nicht"); });
        }
        var gone = w.Cables[w.Cables.Count / 2]; Measure("Kabel weg", y => y.Remove(gone.X, gone.Y));
        var slow = acts.MaxBy(a => a.Value.Ms + a.Value.Step);
        Console.WriteLine($"  Befehle: {string.Join(", ", acts.OrderByDescending(a => a.Value.Ms + a.Value.Step).Take(14).Select(a => $"{a.Key.Trim()} {a.Value.Ms:0.0}+{a.Value.Step:0.0}"))}");
        Check("Tempo: Bauen und Kaufen mit dem Schritt danach", slow.Value.Ms + slow.Value.Step <= 40, $"höchstens {slow.Key.Trim()} mit {slow.Value.Ms:0.0} und {slow.Value.Step:0.0} ms");
        var trips = Enumerable.Range(0, 4).Select(_ => SaveGame.Read(json)).ToArray(); int trip = 0;
        double travel = Least(() => { var x = trips[trip++]; if (x.Do(CommandType.Travel, x.Regions.Idle[0].Place) == 0) throw new Exception("Reise geht nicht"); x.Successor!.Step(); }, trips.Length);
        Check("Tempo: Reise in eine große ruhende Region", travel <= 400, $"{travel:0} ms");
        Check("Tempo: Speichern bleibt unter 60 ms", save <= 60, $"{save:0} ms, laden {load:0} ms");
    }
}
