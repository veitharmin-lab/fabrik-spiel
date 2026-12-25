namespace Fabrik.Sim;

// Je Stadttyp eine Grundform. Was gleich bleibt, macht den Typ erkennbar, der Zufall ändert nur Einzelheiten.

/// <summary>Rund um einen Platz mit Brunnen, das Rathaus an der Stirnseite, kurze Gassen nach außen.</summary>
internal static class SmallTown
{
    public static void Draw(CityDraft d)
    {
        int w = d.Rng.Int(3, 4), x0 = d.CX - w / 2, y0 = d.CY - 1; // Platz w x 3
        for (int x = x0 - 1; x <= x0 + w; x++) { if (!d.Street(x, y0 - 1) || !d.Street(x, y0 + 3)) return; }
        for (int y = y0; y < y0 + 3; y++) { if (!d.Street(x0 - 1, y) || !d.Street(x0 + w, y)) return; }
        for (int y = y0; y < y0 + 3; y++) for (int x = x0; x < x0 + w; x++) d.Paint(x, y, CityGround.Square);
        d.Decorate(x0 + w / 2, y0 + 1, "brunnen");
        d.Decorate(x0, y0, "baum"); d.Decorate(x0 + w - 1, y0 + 2, "baum"); d.Decorate(x0, y0 + 2, "laterne"); d.Decorate(x0 + w - 1, y0, "laterne");
        if (!d.Lot(x0 + d.Rng.Int(0, w - 2), y0 - 3, 2, 2, "rathaus")) return;

        d.Lane(x0 + w, y0 + d.Rng.Int(-1, 3), 0, d.Rng.Int(3, 6), 0.2);
        d.Lane(x0 - 1, y0 + d.Rng.Int(-1, 3), 2, d.Rng.Int(3, 6), 0.2);
        d.Lane(x0 + d.Rng.Int(-1, w), y0 + 3, 1, d.Rng.Int(3, 6), 0.2);
        d.Lane(d.Rng.Int(0, 1) == 0 ? x0 - 1 : x0 + w, y0 - 1, 3, d.Rng.Int(3, 6), 0.2);
        d.JoinRoads();
        foreach (var s in d.StreetsOutward())
            for (int side = 0; side < 4; side++)
            {
                if (d.Full) return;
                if (d.Rng.Unit() < 0.88) d.LotBeside(s, side, 1, 1, "haus");
            }
    }
}

/// <summary>Verzweigt wie ein Ast: eine Hauptstraße, davon Seitenstraßen und Stichstraßen mit Häuserreihen.</summary>
internal static class ResidentialTown
{
    public static void Draw(CityDraft d)
    {
        int axis = d.Axis(); // Hauptstraße waagerecht oder senkrecht
        if (!d.Street(d.CX, d.CY)) return;
        var main = d.Lane(d.CX, d.CY, axis, 30, 0.14);
        main.Reverse(); main.Add((d.CX, d.CY)); main.AddRange(d.Lane(d.CX, d.CY, axis + 2, 30, 0.14));
        int count = 0, turn = d.Rng.Int(0, 1), first = d.Rng.Int(1, 3);
        for (int i = first; i < main.Count; i += 3)
        {
            // Seitenstraßen wechseln die Seite, in der Mitte sind sie länger
            int far = Math.Abs(main[i].X - d.CX) + Math.Abs(main[i].Y - d.CY), dir = axis + 1 + 2 * ((count++ + turn) % 2);
            var branch = d.Lane(main[i].X, main[i].Y, dir % 4, Math.Max(3, d.Rng.Int(6, 12) - far / 4), 0.06);
            for (int k = 3; k < branch.Count; k += 4)
                if (d.Rng.Unit() < 0.55) d.Lane(branch[k].X, branch[k].Y, axis + 2 * d.Rng.Int(0, 1), d.Rng.Int(1, 2));
        }
        d.JoinRoads();
        int block = 0;
        foreach (var s in d.StreetsOutward())
            for (int side = 0; side < 4; side++)
            {
                if (d.Full) return;
                double r = d.Rng.Unit();
                bool wide = side is 1 or 3; // Häuser stehen mit der langen Seite zur Straße
                if (r < 0.07 && d.LotBeside(s, side, 1, 1, "wohnturm")) continue;
                if (r < 0.32 && d.LotBeside(s, side, wide ? 2 : 1, wide ? 1 : 2, "wohnblock")) { block++; continue; }
                if (r < 0.90) { d.LotBeside(s, side, 1, 1, "haus"); continue; }
                int gx = s.X + (side == 0 ? 1 : side == 2 ? -1 : 0), gy = s.Y + (side == 1 ? 1 : side == 3 ? -1 : 0);
                if (!d.Empty(gx, gy)) continue;
                d.Paint(gx, gy, CityGround.Garden); d.Decorate(gx, gy, "baum");
            }
    }
}

/// <summary>Langes Band: eine Werkstraße, links und rechts große Hallen auf Beton, dazwischen Öfen und Tanks.</summary>
internal static class IndustrialTown
{
    public static void Draw(CityDraft d)
    {
        int axis = d.Axis();
        if (!d.Street(d.CX, d.CY)) return;
        // Höchstens ein, zwei Versätze, damit das Band ein Band bleibt
        var east = d.Lane(d.CX, d.CY, axis, 34, 0.035); var west = d.Lane(d.CX, d.CY, axis + 2, 34, 0.035);
        d.JoinRoads();
        var line = new List<(int X, int Y)> { (d.CX, d.CY) };
        for (int i = 0; i < Math.Max(east.Count, west.Count); i++) { if (i < east.Count) line.Add(east[i]); if (i < west.Count) line.Add(west[i]); }
        int ovens = 0, houses = 0; var used = new List<(int X, int Y)>();
        foreach (var s in line)
        {
            if (d.Full) break;
            foreach (int side in new[] { axis + 1, (axis + 3) % 4 })
            {
                double r = d.Rng.Unit();
                bool flat = axis == 0; // Halle mit der langen Seite zur Straße
                if (r < 0.22 && ovens < 2 + d.LotCount / 5 && d.LotBeside(s, side, 2, 2, "ofen")) ovens++;
                else if (r < 0.80 && d.LotBeside(s, side, flat ? 3 : 2, flat ? 2 : 3, "werkhalle")) { }
                else if (r < 0.88 && d.LotBeside(s, side, 1, 1, "tank")) { }
                else if (r > 0.96 && houses < 4 && d.LotBeside(s, side, 1, 1, "haus")) houses++;
            }
            used.Add(s);
        }
        // Betonhof zwischen den Hallen
        foreach (var s in used)
            for (int o = -2; o <= 2; o++) d.Paint(axis == 0 ? s.X : s.X + o, axis == 0 ? s.Y + o : s.Y, CityGround.Yard);
    }
}

/// <summary>Locker und geschwungen: Wege in weiten Bögen am Wasser oder Waldrand, Villen mit Abstand, in der Mitte Kurhaus und Park.</summary>
internal static class SpaTown
{
    public static void Draw(CityDraft d)
    {
        d.NatureWish = 1.1;
        int px = d.CX - 2, py = d.CY;
        if (!d.Lot(px + 1, py - 2, 3, 2, "kurhaus")) return;
        for (int y = py; y < py + 3; y++) for (int x = px; x < px + 5; x++) d.Paint(x, y, CityGround.Garden);
        d.Decorate(px + 2, py + 1, "brunnen");
        foreach (var (x, y) in new[] { (px, py + 2), (px + 4, py + 2), (px, py), (px + 4, py) }) d.Decorate(x, y, "baum");
        // Weg unten um den Park, von seinen Enden gehen die Bögen ab
        for (int x = px - 1; x <= px + 5; x++) if (!d.Street(x, py + 3)) return;
        for (int y = py - 1; y < py + 3; y++) if (!d.Street(px - 1, y) || !d.Street(px + 5, y)) return;
        Curve(d, px - 1, py - 1, -1, -0.3); Curve(d, px + 5, py - 1, 1, -0.3);
        Curve(d, px - 1, py + 3, -0.6, 0.8); Curve(d, px + 5, py + 3, 0.6, 0.8);
        d.JoinRoads();
        for (int round = 0; round < 9 && !d.Full; round++)
        {
            // Reicht der Platz an den Wegen nicht, zweigt weiter draußen ein neuer Bogen ab
            if (round > 0)
            {
                var all = d.StreetsOutward(); var from = all[d.Rng.Int(all.Count / 3, all.Count - 1)]; var (dx, dy) = d.Rng.Direction();
                Curve(d, from.X, from.Y, dx, dy);
            }
            foreach (var s in d.StreetsOutward())
            {
                if (d.Full) break;
                foreach (int side in d.Rng.Int(0, 1) == 0 ? new[] { 3, 0, 1, 2 } : new[] { 2, 1, 0, 3 })
                {
                    if (d.Full || d.Rng.Unit() > 0.62 || Crowded(d, s, side)) continue;
                    if (d.Rng.Unit() < 0.45 && d.LotBeside(s, side, 2, 1, "hotel")) continue;
                    d.LotBeside(s, side, 1, 1, "villa");
                }
            }
        }
        d.Prune(); // keine Gärten an Wegen, die wieder wegfallen
        // Gärten zwischen den Villen
        foreach (var s in d.StreetsOutward())
            foreach (var (ox, oy) in new[] { (1, 0), (0, 1), (-1, 0), (0, -1) })
            {
                if (!d.Empty(s.X + ox, s.Y + oy) || d.Rng.Unit() > 0.55) continue;
                d.Paint(s.X + ox, s.Y + oy, CityGround.Garden);
                double r = d.Rng.Unit();
                if (r < 0.5) d.Decorate(s.X + ox, s.Y + oy, r < 0.33 ? "baum" : "hecke");
            }
    }

    /// <summary>Zwischen zwei Häusern bleibt ein Feld frei.</summary>
    static bool Crowded(CityDraft d, (int X, int Y) s, int side)
    {
        int x = s.X + (side == 0 ? 1 : side == 2 ? -1 : 0), y = s.Y + (side == 1 ? 1 : side == 3 ? -1 : 0);
        return d.SolidNear(x, y);
    }

    static void Curve(CityDraft d, int sx, int sy, double dx, double dy)
    {
        const double cos = 12 / 13.0, sin = 5 / 13.0; // Drehung um gut 22 Grad ohne Winkelfunktionen
        double l = Math.Sqrt(dx * dx + dy * dy); dx /= l; dy /= l;
        double x = sx, y = sy; int cx = sx, cy = sy, bend = d.Rng.Int(0, 1) * 2 - 1, hold = d.Rng.Int(4, 7);
        for (int i = 0; i < 24; i++)
        {
            if (--hold < 0) { bend = -bend; hold = d.Rng.Int(6, 10); }
            // Von drei Richtungen die nehmen, die am Ufer oder Waldrand entlangführt, sonst weiter im Bogen
            double best = double.MaxValue, bx = dx, by = dy;
            for (int k = -1; k <= 1; k++)
            {
                double nx = dx * cos - dy * sin * k, ny = dy * cos + dx * sin * k;
                if (k == 0) (nx, ny) = (dx, dy);
                double near = d.Nature((int)Math.Round(x + nx * 4), (int)Math.Round(y + ny * 4));
                double cost = Math.Min(Math.Abs(near - 3), 14) * 0.35 + (k == bend ? 0 : k == 0 ? 0.45 : 0.9) + d.Rng.Unit() * 0.3;
                if (cost < best) { best = cost; bx = nx; by = ny; }
            }
            dx = bx; dy = by; x += dx; y += dy;
            int tx = (int)Math.Round(x), ty = (int)Math.Round(y);
            while (cx != tx || cy != ty)
            {
                if (Math.Abs(tx - cx) > Math.Abs(ty - cy)) cx += Math.Sign(tx - cx); else cy += Math.Sign(ty - cy);
                if (i > 3 && d.StreetsAround(cx, cy) > 5 || !d.Street(cx, cy)) return; // andere Wege nicht berühren
            }
        }
    }
}

/// <summary>Strenges Raster aus langen, gleichen Hallen, dazwischen gerade Straßen, am Rand Kühlung und Büros.</summary>
internal static class ComputeTown
{
    public static void Draw(CityDraft d)
    {
        bool flat = d.Axis() == 0;
        int w = flat ? 4 : 2, h = flat ? 2 : 4, stepX = w + 1, stepY = h + 1;
        int need = d.Target / 9 + 1; // eine Halle samt Kühlung
        int columns = Math.Max(2, (int)Math.Round(Math.Sqrt(need * stepY / (double)stepX)) + d.Style % 3 - 1), rows = (need + columns - 1) / columns;
        int x0 = d.CX - columns * stepX / 2, y0 = d.CY - rows * stepY / 2;
        var plots = new List<(int C, int R)>();
        for (int r = -4; r < rows + 4; r++) for (int c = -2; c < columns + 2; c++) plots.Add((c, r));
        plots = plots.OrderBy(p => Math.Max(Math.Abs(p.C * 2 + 1 - columns) * rows, Math.Abs(p.R * 2 + 1 - rows) * columns)).ThenBy(p => p.R).ThenBy(p => p.C).ToList();

        // Erst nachsehen, welche Parzellen ganz frei sind, dann Straßen, dann Hallen
        var good = new List<(int C, int R)>();
        foreach (var (c, r) in plots)
        {
            int x = x0 + c * stepX, y = y0 + r * stepY; bool free = true;
            for (int cy = y - 1; cy <= y + h && free; cy++) for (int cx = x - 1; cx <= x + w && free; cx++) free = d.Empty(cx, cy);
            if (free && (good.Count == 0 || good.Any(g => Math.Abs(g.C - c) + Math.Abs(g.R - r) == 1))) good.Add((c, r));
            if (good.Count == need) break;
        }
        if (good.Count < need) return;
        foreach (var (c, r) in good)
        {
            int x = x0 + c * stepX, y = y0 + r * stepY;
            for (int cx = x - 1; cx <= x + w; cx++) { d.Street(cx, y - 1); d.Street(cx, y + h); }
            for (int cy = y; cy < y + h; cy++) { d.Street(x - 1, cy); d.Street(x + w, cy); }
        }
        d.JoinRoads();
        int left = good.Min(g => g.C), right = good.Max(g => g.C);
        bool coolLeft = d.Rng.Int(0, 1) == 0;
        foreach (var (c, r) in good)
        {
            int x = x0 + c * stepX, y = y0 + r * stepY;
            d.Lot(x, y, w, h, "rechenhalle");
            if (c == (coolLeft ? left : right)) for (int k = 0; k < h; k += flat ? 1 : 2) d.Lot(coolLeft ? x - 2 : x + w + 1, y + k, 1, 1, "kuehlung");
            if (c == (coolLeft ? right : left) && r % 2 == 0) d.Lot(coolLeft ? x + w + 1 : x - 2, y, 1, 1, "buero");
        }
        // Rest mit Kühlung an den Rand
        foreach (var s in d.StreetsOutward().AsEnumerable().Reverse())
            for (int side = 0; side < 4 && !d.Full; side++) d.LotBeside(s, side, 1, 1, "kuehlung");
    }
}
