using System;
using System.Collections.Generic;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Prüft die Kamera über der Region ohne ein einziges Bild: Trifft die Maus das Feld, das man sieht, und kommt man überall hin und zurück?</summary>
public static class RealmCheck
{
    /// <summary>Gibt zurück, wie viele Prüfungen gescheitert sind.</summary>
    public static int Run(int seeds)
    {
        int failed = 0, all = 0;
        foreach (var home in new[] { Climate.Meadow, Climate.Desert, Climate.Mountains })
            for (int seed = 1; seed <= seeds; seed++)
            {
                var maps = new[] { Board.New(seed, Layer.Country, home, 8_000).Map, Board.New(seed, Layer.Continent, home, 64_000).Map, Board.New(seed, Layer.Planet, home, 800_000).Map };
                foreach (var screen in new[] { new Vector2(1600, 900), new Vector2(1200, 900), new Vector2(2100, 900) })
                {
                    var test = new Test(maps, seed, screen);
                    foreach (var (name, ok, note) in test.All())
                    {
                        all++;
                        if (ok) continue;
                        failed++;
                        if (failed <= 40) GD.PrintErr($"FEHLER {home} {seed} {screen.X}x{screen.Y}: {name} {note}");
                    }
                }
            }
        GD.Print(failed == 0 ? $"Kamera: alle {all} Prüfungen bestanden" : $"Kamera: {failed} von {all} gescheitert");
        return failed;
    }

    sealed class Test(BoardMap[] maps, int seed, Vector2 screen)
    {
        readonly Random _rng = new(seed);
        RealmCamera New(Layer? opened) { var c = new RealmCamera(maps[0], maps[1], maps[2]) { Opened = opened }; c.Resize(screen); c.JumpTo(c.Fit(opened ?? Layer.Country)); return c; }
        static void Rest(RealmCamera c, int most = 600) { for (int i = 0; i < most && c.Moving; i++) c.Step(1 / 60.0); }
        static bool Sane(RealmCamera c) => double.IsFinite(c.Lon) && double.IsFinite(c.Lat) && double.IsFinite(c.Km) && c.Km > 0;

        public IEnumerable<(string, bool, string)> All()
        {
            foreach (var layer in Layers.All) foreach (var r in Cells(layer.Layer)) yield return r;
            foreach (var r in Holds()) yield return r;
            foreach (var r in Travels()) yield return r;
            yield return Wild();
        }

        /// <summary>Was an einer Stelle gezeichnet wird, muss dort auch anzuklicken sein, bei jedem Zoom und jedem Blick.</summary>
        IEnumerable<(string, bool, string)> Cells(Layer l)
        {
            var c = New(Layer.Planet); var map = maps[(int)l];
            int wrong = 0, seen = 0; string note = "";
            for (int i = 0; i < 60; i++)
            {
                double near = l == Layer.Planet ? 1 + _rng.NextDouble() * 2.4 : 0.35 + _rng.NextDouble() * 2.6;
                int around = _rng.Next(map.Count);
                c.JumpTo(c.Fit(l) / near, map.LonOf(map.X(around)), Math.Clamp(map.LatOf(map.Y(around)), -62, 62));
                for (int k = 0; k < 40; k++)
                {
                    int cell = _rng.Next(map.Count);
                    var (at, front) = c.ScreenOf(l, cell);
                    if (front < 0.12f || !new Rect2(Vector2.Zero, screen).HasPoint(at)) continue;
                    seen++;
                    if (c.CellAt(l, at) == cell) continue;
                    wrong++; note = $"Feld {cell}, getroffen {c.CellAt(l, at)}, nah {near:0.00}, rund {c.Round:0.00}, vorn {front:0.00}";
                }
            }
            yield return ($"Feld unter dem Bild, {l}", wrong == 0 && seen > 100, $"{wrong} von {seen}, {note}");
        }

        /// <summary>Beim Hineinzoomen bleibt der Ort unter der Maus.</summary>
        IEnumerable<(string, bool, string)> Holds()
        {
            foreach (var l in Layers.All)
            {
                var c = New(l.Layer);
                double worst = 0; string where = "";
                for (int i = 0; i < 12; i++)
                {
                    c.Show(l.Layer); Rest(c);
                    var mouse = c.Middle + new Vector2((float)(_rng.NextDouble() - 0.5) * screen.X * 0.4f, (float)(_rng.NextDouble() - 0.5) * screen.Y * 0.4f);
                    if (c.At(mouse, true) is not { } before) continue;
                    c.ZoomBy(1.5, mouse); Rest(c);
                    var after = c.Project(before.lon, before.lat, true).at;
                    if (after.DistanceTo(mouse) > worst) { worst = after.DistanceTo(mouse); where = $"Maus {mouse}, nah {c.Near(l.Layer):0.00}, aktiv {c.Active}"; }
                }
                yield return ($"Ort bleibt unter der Maus, {l.Name}", worst < 3, $"{worst:0.0} Punkte daneben, {where}");
            }
        }

        IEnumerable<(string, bool, string)> Travels()
        {
            // Von ganz außen mit der Maus auf der Heimat bis in die Region
            var c = New(Layer.Planet);
            c.Show(Layer.Planet); Rest(c);
            for (int i = 0; i < 80; i++)
            {
                var goal = c.Active is { } a ? c.ScreenOf(a, maps[(int)a].Places[0].X + 0.5, maps[(int)a].Places[0].Y + 0.5).at : c.RegionRect.GetCenter();
                c.ZoomBy(1.25, goal); Rest(c);
            }
            var r = c.RegionRect; var off = r.GetCenter().DistanceTo(c.Middle);
            yield return ("Hinein bis zur Region", c.Active == null && (r.Size.X > screen.X * 0.5f || r.Size.Y > screen.Y * 0.5f), $"aktiv {c.Active}, Region {r.Size}");
            yield return ("Region landet in der Mitte", off < 2, $"{off:0.0} daneben");
            // Und mit festgehaltener Maus wieder hinaus
            for (int i = 0; i < 80; i++) { c.ZoomBy(1 / 1.25, screen * 0.3f); Rest(c); }
            yield return ("Hinaus bis zum Planeten", c.Active == Layer.Planet && Math.Abs(c.Near(Layer.Planet) - 1) < 0.01, $"aktiv {c.Active}, {c.Near(Layer.Planet):0.00}");
            // Neben der Heimat ist auf jeder Ebene Schluss
            foreach (var l in Layers.All)
            {
                c = New(l.Layer); c.Show(l.Layer); Rest(c);
                for (int i = 0; i < 40; i++) if (Away(c, l.Layer) is { } mouse) { c.ZoomBy(1.25, mouse); Rest(c); }
                yield return ($"Fremdes Gebiet hält den Zoom an, {l.Name}", c.Active == l.Layer, $"aktiv {c.Active}, nah {c.Near(l.Layer):0.00}");
            }
            // Hinfliegen kommt an
            foreach (var l in Layers.All)
            {
                c = New(Layer.Planet); var m = maps[(int)l.Layer];
                foreach (var p in m.Places)
                {
                    c.FlyTo(l.Layer, p.X + 0.5, p.Y + 0.5, 1.8); Rest(c);
                    var at = c.ScreenOf(l.Layer, p.X + 0.5, p.Y + 0.5).at;
                    bool ok = !c.Moving && new Rect2(screen * 0.12f, screen * 0.76f).HasPoint(at);
                    if (!ok || p == m.Places[^1]) { yield return ($"Hinfliegen, {l.Name}", ok, $"{p.Name} liegt bei {at}, fährt noch {c.Moving}"); break; }
                }
            }
            // Ganz draußen passt jede Karte auf den Schirm und liegt frei
            foreach (var l in new[] { Layer.Country, Layer.Continent })
            {
                c = New(l); c.Show(l); Rest(c);
                var rect = c.RectOf(l);
                yield return ($"Karte passt auf den Schirm, {l}", rect.Position.X > 0 && rect.Position.Y > 0 && rect.End.X < screen.X && rect.End.Y < screen.Y, $"{rect}");
            }
            // Ohne offene Ebene sieht man höchstens das Land im Nebel
            c = New(null);
            for (int i = 0; i < 60; i++) { c.ZoomBy(1 / 1.25, c.Middle); Rest(c); }
            yield return ("Region allein", c.Active == null && c.Near(Layer.Country) > 0.99, $"aktiv {c.Active}, nah {c.Near(Layer.Country):0.00}");
        }

        /// <summary>Ein Punkt auf der Karte, der weder die Heimat noch ihr Rand ist.</summary>
        Vector2? Away(RealmCamera c, Layer l)
        {
            var home = maps[(int)l].Places[0];
            for (int i = 0; i < 200; i++)
            {
                var p = new Vector2((float)_rng.NextDouble() * screen.X, (float)_rng.NextDouble() * screen.Y);
                if (c.PointAt(l, p) is not { } at) continue;
                if (Math.Abs(at.x - home.X - 0.5) < 4 && Math.Abs(at.y - home.Y - 0.5) < 4) continue;
                if (l == Layer.Country) return p;
                // Weit genug weg von der kleineren Karte, in echten Kilometern
                var inner = maps[(int)l - 1]; var (lon, lat) = c.At(p, true)!.Value;
                double f = double.DegreesToRadians(lat), g = double.DegreesToRadians(inner.Lat), cos = Math.Sin(f) * Math.Sin(g) + Math.Cos(f) * Math.Cos(g) * Math.Cos(double.DegreesToRadians(lon - inner.Lon));
                if (6371 * Math.Acos(Math.Clamp(cos, -1, 1)) > inner.Width * inner.Spec.KmPerCell * 0.75) return p;
            }
            return null;
        }

        /// <summary>Wildes Drehen, Ziehen und Springen darf nie ins Leere führen.</summary>
        (string, bool, string) Wild()
        {
            var c = New(Layer.Country);
            for (int i = 0; i < 3000; i++)
            {
                var mouse = new Vector2((float)_rng.NextDouble() * screen.X, (float)_rng.NextDouble() * screen.Y);
                switch (_rng.Next(6))
                {
                    case 0: c.ZoomBy(1.3, mouse); break;
                    case 1: c.ZoomBy(1 / 1.3, mouse); break;
                    case 2: c.DragBy(mouse - screen / 2); break;
                    case 3: var l = (Layer)_rng.Next(3); if (_rng.Next(4) == 0) c.Show(l); else c.FlyTo(l, _rng.NextDouble() * maps[(int)l].Width, _rng.NextDouble() * maps[(int)l].Height, 0.5 + _rng.NextDouble() * 3); break;
                    case 4: if (_rng.Next(5) == 0) c.FlyHome(); break;
                    default: if (_rng.Next(20) == 0) c.Opened = (Layer)Math.Max((int)c.Opened!, _rng.Next(3)); break;
                }
                c.Step(_rng.NextDouble() * 0.1);
                if (!Sane(c)) return ("Wildes Bedienen", false, $"nach {i} Schritten: {c.Lon} {c.Lat} {c.Km}");
                if (c.Km > c.Fit(c.Farthest) * 1.001) return ("Wildes Bedienen", false, $"zu weit draußen nach {i} Schritten");
            }
            return ("Wildes Bedienen", true, "");
        }
    }
}
