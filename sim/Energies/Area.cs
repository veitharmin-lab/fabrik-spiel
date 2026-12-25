namespace Fabrik.Sim;

// Flächen ziehen: Module und Spiegel braucht man zu Dutzenden. Eine gezogene Fläche ist eine einzige Baustelle, wie ein Bauplan: Die Gehilfen
// bauen sie auch allein zu Ende, Stück für Stück, sobald eines vom Hof kommt, und ein Klick nimmt den Rest wieder weg.

public sealed partial class World
{
    /// <summary>Was man als Fläche ziehen kann.</summary>
    public static bool IsArea(EntityKind k) => k == EntityKind.Mirror || IsModule(k);

    /// <summary>Rastet auf ein Modul ein, das hier schon liegt, damit Flächen aneinanderpassen und das neue genau auf dem alten landet.</summary>
    public (int x, int y) SnapArea(EntityKind k, int x, int y) => k == EntityKind.CrystalModule && At(x + 1, y + 1) is SunModule m ? (m.X, m.Y) : (x, y);

    /// <summary>
    /// Wohin etwas rutscht, das man fast richtig hält: Module und Wechselrichter in das Raster der Nachbarn, damit die Schienen zusammenpassen,
    /// Sandspeicher und Turm voreinander, damit die Rutsche trifft. Höchstens ein Feld weit, sonst bleibt es, wo es ist.
    /// </summary>
    public (int x, int y) SnapSpot(EntityKind k, int x, int y)
    {
        var best = SnapArea(k, x, y); int least = 3;
        if (best != (x, y)) return best;
        if (k is EntityKind.Module or EntityKind.CrystalModule or EntityKind.Inverter)
        {
            void Beside(EntityKind of, int nx, int ny)
            {
                if (!(IsModule(of) || of == EntityKind.Inverter && IsModule(k)) || Math.Abs(nx - x) > 4 || Math.Abs(ny - y) > 4) return;
                Try(nx + 3, ny); Try(nx - 3, ny); Try(nx, ny + 3); Try(nx, ny - 3);
            }
            for (int oy = y - 2; oy <= y + 4; oy++) for (int ox = x - 2; ox <= x + 4; ox++) if (At(ox, oy) is SunModule or Inverter) { var e = At(ox, oy)!; Beside(e.Kind, e.X, e.Y); }
            foreach (var o in _orders) if (o.Type == OrderType.Build) Beside(o.Kind, o.X, o.Y);
        }
        else if (k is EntityKind.SandStore or EntityKind.SunTower)
        {
            // Der Speicher ist drei Felder breit, der Turm vier: Beide mittigen Plätze passen
            void Dock(EntityKind of, int nx, int ny)
            {
                if (of != (k == EntityKind.SandStore ? EntityKind.SunTower : EntityKind.SandStore)) return;
                int sign = k == EntityKind.SandStore ? 1 : -1, near = k == EntityKind.SandStore ? -3 : -4, far = k == EntityKind.SandStore ? 4 : 3;
                for (int i = 0; i <= 1; i++) { Try(nx + far, ny + sign * i); Try(nx + near, ny + sign * i); Try(nx + sign * i, ny + far); Try(nx + sign * i, ny + near); }
            }
            foreach (var t in _sunTowers) Dock(t.Kind, t.X, t.Y);
            foreach (var s in _sandStores) Dock(s.Kind, s.X, s.Y);
            foreach (var o in _orders) if (o.Type == OrderType.Build) Dock(o.Kind, o.X, o.Y);
        }
        return best;

        void Try(int tx, int ty)
        {
            int far = Math.Abs(tx - x) + Math.Abs(ty - y);
            if (far >= least || Math.Abs(tx - x) > 1 || Math.Abs(ty - y) > 1 || !NoOrders(k, tx, ty) || !Fits(k, tx, ty)) return;
            (best, least) = ((tx, ty), far);
        }
    }

    /// <summary>
    /// Alle Stellen, an denen beim Ziehen von einer Ecke zur anderen etwas entstünde. Module liegen im Raster ab der ersten Ecke. Spiegel suchen sich
    /// ihren Platz selbst, vom Turm nach außen, und nur dort, wo sie gut sehen und keinem anderen das Licht nehmen.
    /// </summary>
    /// <param name="x0">linke obere Ecke des ersten Stücks</param>
    /// <param name="x1">linke obere Ecke des letzten</param>
    public List<(int x, int y)> AreaSpots(EntityKind k, int x0, int y0, int x1, int y1)
    {
        var spots = new List<(int x, int y)>();
        if (!IsArea(k)) return spots;
        (x0, y0) = SnapArea(k, x0, y0);
        const int far = BlueprintRules.MaxSide;
        x1 = Math.Clamp(x1, x0 - far, x0 + far); y1 = Math.Clamp(y1, y0 - far, y0 + far);
        if (k != EntityKind.Mirror)
        {
            int size = SizeOf(k), wide = Math.Abs(x1 - x0) / size, tall = Math.Abs(y1 - y0) / size, dx = x1 < x0 ? -size : size, dy = y1 < y0 ? -size : size;
            for (int j = 0; j <= tall; j++)
                for (int i = 0; i <= wide; i++)
                {
                    var (x, y) = SnapArea(k, x0 + i * dx, y0 + j * dy);
                    if (NoOrders(k, x, y) && Fits(k, x, y) && !spots.Contains((x, y))) spots.Add((x, y));
                }
            return spots;
        }
        if (_sunTowers.Count == 0) return spots;
        var there = new HashSet<(int x, int y)>(); // Spiegel, die schon stehen oder geplant sind, und die neuen
        foreach (var m in _mirrors) there.Add((m.X, m.Y));
        foreach (var o in _orders) if (o is { Kind: EntityKind.Mirror, Type: OrderType.Build }) there.Add((o.X, o.Y));
        var open = new List<(long Square, int Y, int X, SunTower Tower)>();
        for (int y = Math.Min(y0, y1); y <= Math.Max(y0, y1); y++)
            for (int x = Math.Min(x0, x1); x <= Math.Max(x0, x1); x++)
            {
                if (TowerFor(x, y) is not { } t || Worker.Distance(x + 1, y + 1, t.X, t.Y, t.Size) < SunRules.TowerGap + 1 || !NoOrders(k, x, y) || !Fits(k, x, y)) continue;
                var (dx, dy) = FromTower(t.X, t.Y, x, y);
                open.Add(((long)dx * dx + dy * dy, y, x, t));
            }
        open.Sort((a, b) => a.Square != b.Square ? a.Square.CompareTo(b.Square) : a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
        var taken = new HashSet<(int, int)>();
        foreach (var (_, y, x, t) in open)
        {
            if (taken.Contains((x, y)) || taken.Contains((x + 1, y)) || taken.Contains((x, y + 1)) || taken.Contains((x + 1, y + 1))) continue;
            if (MirrorSightAt(x, y, t, there) < SunRules.SeesWell || Shades(x, y, t)) continue;
            spots.Add((x, y)); there.Add((x, y));
            taken.Add((x, y)); taken.Add((x + 1, y)); taken.Add((x, y + 1)); taken.Add((x + 1, y + 1));
        }
        return spots;

        // Nähme er einem anderen weiter hinten zu viel weg?
        bool Shades(int x, int y, SunTower t)
        {
            const int reach = SunRules.TowerReach / 6 + 2;
            for (int oy = y - reach; oy <= y + reach; oy++)
                for (int ox = x - reach; ox <= x + reach; ox++)
                    if ((ox != x || oy != y) && there.Contains((ox, oy)) && ShadeOf(ox, oy, x, y, t) > 100 - SunRules.SeesWell) return true;
            return false;
        }
    }

    /// <summary>Legt die Fläche hin. Ergebnis: Zahl der neuen Stücke.</summary>
    /// <param name="to">letzte Ecke als y mal Breite plus x</param>
    int PlanArea(EntityKind k, int x, int y, int to)
    {
        if (!IsArea(k) || !InBounds(x, y) || to < 0 || to >= Width * Height) return 0;
        int x1 = to % Width, y1 = to / Width;
        if (!InSight((x + x1 + SizeOf(k)) / 2.0, (y + y1 + SizeOf(k)) / 2.0)) return 0;
        var spots = AreaSpots(k, x, y, x1, y1);
        if (spots.Count > 0) _placed++;
        foreach (var (sx, sy) in spots) AddOrder(new Order(OrderType.Build, k, sx, sy, Dir.East) { Site = _placed, Unpaid = true });
        return spots.Count;
    }
}
