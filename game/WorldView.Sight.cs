using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Kameras (sim/Sight.cs) im Bild: Wo das eigene Stromnetz hinreicht, weicht das Dunkel sanft zurück. An den Masten dort hängt eine kleine Kamera.
public partial class WorldView
{
    const float SightFade = 1.6f; // Sekunden, bis eine Stelle ganz hell oder dunkel geworden ist
    const int SightSoft = 2;      // über so viele Felder läuft der Rand nach außen aus

    // Helligkeit je Ecke zwischen den Feldern, 0 bis 1, jetzt und am Ende des Überblendens
    float[] _bright = [], _brightGoal = []; int[] _brightSum = [];
    World? _brightOf;
    int _brightVersion;
    float _brightAge = SightFade;

    /// <summary>Sieht nach, ob irgendwo etwas hell oder dunkel geworden ist, und blendet dorthin über.</summary>
    void StepBright(float delta)
    {
        bool fresh = _brightOf != Sim; // gerade geladen: sofort so, wie es ist
        if (fresh) { (_brightOf, _brightVersion, _brightAge) = (Sim, 0, SightFade); _bright = new float[(Sim.Width + 1) * (Sim.Height + 1)]; _brightGoal = new float[_bright.Length]; }
        if (Sim.WatchVersion != _brightVersion)
        {
            _brightVersion = Sim.WatchVersion; _brightAge = 0;
            SetBrightGoal();
            if (fresh) { _brightGoal.CopyTo(_bright, 0); _brightAge = SightFade; }
        }
        if (_brightAge >= SightFade) return;
        float part = Math.Min(1, delta / (SightFade - _brightAge));
        _brightAge += delta;
        for (int i = 0; i < _bright.Length; i++) _bright[i] += (_brightGoal[i] - _bright[i]) * part;
    }

    /// <summary>Jedes Feld, das die Kameras sehen, ist ganz hell, daneben läuft es weich aus. Gezählt wird mit Summen über Rechtecke, das geht auch auf großen Karten schnell.</summary>
    void SetBrightGoal()
    {
        int w = Sim.Width, h = Sim.Height, row = w + 1;
        if (_brightSum.Length != _brightGoal.Length) _brightSum = new int[_brightGoal.Length];
        var sum = _brightSum; // Rand oben und links bleibt immer null
        for (int y = 0; y < h; y++)
            for (int x = 0, line = 0; x < w; x++) { if (Sim.Watched(x, y)) line++; sum[(y + 1) * row + x + 1] = sum[y * row + x + 1] + line; }
        for (int y = 0; y <= h; y++)
            for (int x = 0; x <= w; x++)
            {
                int x0 = Math.Max(0, x - SightSoft), x1 = Math.Min(w, x + SightSoft), y0 = Math.Max(0, y - SightSoft), y1 = Math.Min(h, y + SightSoft);
                float part = (float)(sum[y1 * row + x1] - sum[y0 * row + x1] - sum[y1 * row + x0] + sum[y0 * row + x0]) / ((x1 - x0) * (y1 - y0));
                _brightGoal[y * row + x] = Math.Min(1, part * 2); // genau am Rand ist die Hälfte hell
            }
    }
    /// <summary>Neben der Karte läuft es aus.</summary>
    internal float BrightAt(int x, int y)
    {
        int cx = Math.Clamp(x, 0, Sim.Width), cy = Math.Clamp(y, 0, Sim.Height), off = Math.Max(Math.Abs(x - cx), Math.Abs(y - cy));
        return _bright[cy * (Sim.Width + 1) + cx] * Math.Max(0, 1 - off / 4f);
    }

    (int W, int H) _shade;
    Vector2[] _shadeAt = []; Color[] _shadeColor = []; int[] _shadeFaces = [];
    /// <summary>Dasselbe Dunkel wie ohne Kameras, aber nur dort, wo weder die Figur noch eine Kamera hinsieht.</summary>
    void DrawSightWithCameras(Color dark)
    {
        var view = GetCanvasTransform().AffineInverse() * GetViewportRect();
        int step = view.Size.X > 90 * TileW ? 2 : 1; // ganz draußen reicht es gröber
        int x0 = (Mathf.FloorToInt(view.Position.X / TileW) - 1) / step * step - step, y0 = (Mathf.FloorToInt(view.Position.Y / TileH) - 1) / step * step - step;
        int w = ((int)(view.Size.X / TileW) + 4) / step + 3, h = ((int)(view.Size.Y / TileH) + 4) / step + 3;
        if (_shade != (w, h))
        {
            _shade = (w, h); _shadeAt = new Vector2[w * h]; _shadeColor = new Color[w * h]; _shadeFaces = new int[(w - 1) * (h - 1) * 6];
            for (int y = 0, f = 0; y < h - 1; y++)
                for (int x = 0; x < w - 1; x++) { int a = y * w + x; foreach (int i in (ReadOnlySpan<int>)[a, a + 1, a + w, a + 1, a + w + 1, a + w]) _shadeFaces[f++] = i; }
        }
        var me = PositionOf(Sim.Player) / new Vector2(TileW, TileH);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int cx = x0 + x * step, cy = y0 + y * step;
                float away = Mathf.Clamp((float)(me.DistanceTo(new Vector2(cx, cy)) - CrewRules.Sight + 0.5f) / 2.5f, 0, 1);
                _shadeAt[y * w + x] = new Vector2(cx * TileW, cy * TileH);
                _shadeColor[y * w + x] = new Color(dark, dark.A * Math.Min(away, 1 - BrightAt(cx, cy)));
            }
        RenderingServer.CanvasItemAddTriangleArray(GetCanvasItem(), _shadeFaces, _shadeAt, _shadeColor);
    }

    static readonly Color CameraEdge = new("14181c"), CameraTop = new("c9ccc2"), CameraSide = new("7f8d93"), CameraLens = new("8fc0cf");
    /// <summary>Kleine Kamera am Schaft, die sich langsam umsieht. So erkennt man auch in der Welt, woher man das sieht.</summary>
    void DrawCamera(Pole p)
    {
        if (!Sim.LooksOut(p)) return;
        var foot = PoleFoot(p.X, p.Y); float turn = (float)((_time + Shapes.Hash(p.X, p.Y) % 12) % 12); // schaut 5,7 s nach rechts, dreht sich, schaut nach links
        int side = turn < 5.7f ? 1 : turn < 6 ? 0 : turn < 11.7f ? -1 : 0;
        void Dot(int x, int y, int wide, int high, Color c) => (_on ?? this).DrawRect(new Rect2(foot + new Vector2(side < 0 ? -x - wide : x, y) * Atlas.Scale, new Vector2(wide, high) * Atlas.Scale), Fade(c));
        if (side == 0) { Dot(-3, -27, 6, 6, CameraEdge); Dot(-2, -26, 4, 1, CameraTop); Dot(-2, -25, 4, 3, CameraSide); Dot(-1, -25, 2, 2, CameraLens); return; }
        Dot(0, -23, 4, 2, CameraEdge);                                     // Halter
        Dot(1, -27, 10, 5, CameraEdge);
        Dot(2, -26, 8, 1, CameraTop); Dot(2, -25, 6, 2, CameraSide); Dot(8, -25, 2, 2, CameraLens);
    }

    /// <summary>Weit weg und ohne Gehilfen wartet, was man plant, bis man selbst hinkommt. Das steht dann unter dem, was die kleine Karte sonst sagt. Wo ein Klick nichts anlegt, steht es nicht.</summary>
    internal string RemoteTip(string text)
    {
        if (!Sim.HasCameras || Sim.HelperLevel > 0 || WaitsForMe(RemoteWork()) is not { Length: > 0 } wait) return text;
        return text == "" ? wait : $"{text}\n{wait}";
    }
    /// <summary>Der Satz dazu, sobald eins der Teile zu weit weg ist, leer, wenn jemand hinkommt. Auch die Übersicht beim Abriss eines Bereichs zeigt ihn.</summary>
    internal string WaitsForMe(IEnumerable<Rect2I> parts)
    {
        if (!Sim.HasCameras || Sim.HelperLevel > 0) return "";
        var me = new Vector2((float)Sim.Player.X, (float)Sim.Player.Y);
        return parts.Any(at => me.DistanceTo(me.Clamp(at.Position, at.End)) > CrewRules.Sight) ? T("ohne Gehilfen musst du selbst hin") : "";
    }
    internal static Rect2I FieldOf(Entity e) => new(e.X, e.Y, e.Size, e.Size);
    /// <summary>Was das Werkzeug in der Hand hier in Auftrag gäbe, Teil für Teil. Leer, wenn ein Klick nichts anlegt.</summary>
    IEnumerable<Rect2I> RemoteWork()
    {
        var at = Main.Spot;
        if (Main.Tool == Tool.Demolish && Main.Clearing is { } area) return Main.ClearingAsks ? [] : area.Parts.Select(FieldOf); // liegt er fest, steht es in der Übersicht
        if (Main.Tool == Tool.Demolish) return Main.CancelTarget == null && Main.DemolishTarget is { } e && World.CanRemove(e) && Sim.InSight(e.X + 0.5, e.Y + 0.5) ? [FieldOf(e)] : [];
        if (Main.Tool == Tool.Blueprint) return HeldInSight ? _fits.Where(f => f.Value == PartFit.Free).Select(f => new Rect2I(Main.HeldCorner + new Vector2I(f.Key.X, f.Key.Y), Vector2I.One * f.Key.Size)) : [];
        if (Main.KindOf(Main.Tool) is not { } kind) return [];
        int size = World.SizeOf(kind);
        if (Main.Dragging)
        {
            var (from, to) = Main.AreaCorners;
            return Sim.InSight((from.X + to.X + size) / 2.0, (from.Y + to.Y + size) / 2.0) ? Main.AreaSpots.Select(s => new Rect2I(s.x, s.y, size, size)) : [];
        }
        return Orders(kind, at) ? [new(at, size, size)] : [];
    }
    /// <summary>Legt ein Klick hier etwas Neues an? Nicht, wenn Platz oder Geld fehlt, zwei Stoffe zusammenkämen oder es dort schon liegt.</summary>
    bool Orders(EntityKind kind, Vector2I at)
    {
        if (!Sim.CanPlan(kind, at.X, at.Y) || Sim.OrderOn(kind, at.X, at.Y)?.Kind == kind) return false;
        if (kind == EntityKind.Pipe) return !HasPipe(at.X, at.Y) && Sim.PipeClash(at.X, at.Y, Main.BuildDir, PipeRules.Single) == null;
        return !(kind == EntityKind.Cable && Sim.CableAt(at.X, at.Y) != null || World.IsBelting(kind) && Sim.At(at.X, at.Y) is { } lies && lies.Kind == kind && lies.Dir == Main.BuildDir) && Sim.PlanClash(kind, at.X, at.Y, Main.BuildDir) == null;
    }
}

public partial class Main
{
    /// <summary>Mitte des Bildes in der Welt.</summary>
    internal Vector2 CameraAt => _camera.Position;

    const float NearLight = 24; // Bildpunkte. So genau trifft man ein Kabel, wenn die ganze Region im Bild ist

    /// <summary>
    /// Wer in der Fernsicht etwas in die Hand nimmt, landet zum Bauen dort, wohin die Maus zeigt, wenn eine Kamera die Stelle sieht oder dicht daneben hinsieht.
    /// Zeigt sie auf das Schild einer Stadt, ist die Stadt gemeint. Liegt sie über einer Leiste, etwa dem Katalog, geht es dorthin zurück, wo man vor dem Herauszoomen war. Sonst zur Figur.
    /// </summary>
    void FlyToWork()
    {
        var at = _hud.Covers(_mouse) ? _view.PositionOf(Sim.Player) + _look : _region?.Plates.At(_mouse) is { } c ? CenterOf(c) : ToScreen.AffineInverse() * _mouse;
        if (Lit(at) is { } there) FlyTo(() => there); else FlyHome();
    }
    /// <summary>Die nächste Stelle, die eine Kamera sieht, höchstens ein paar Bildpunkte entfernt.</summary>
    Vector2? Lit(Vector2 at)
    {
        if (Sim.Watched(at.X / WorldView.TileW, at.Y / WorldView.TileH)) return at;
        if (!Sim.HasCameras) return null;
        float reach = NearLight / CameraZoom; var (from, to) = (WorldView.ToCell(at - Vector2.One * reach), WorldView.ToCell(at + Vector2.One * reach)); Vector2? best = null;
        for (int y = from.Y; y <= to.Y; y++)
            for (int x = from.X; x <= to.X; x++)
                if (Sim.Watched(x, y) && WorldView.CellCenter(x, y) is var cell && cell.DistanceTo(at) < reach) { reach = cell.DistanceTo(at); best = cell; }
        return best;
    }
}
