using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Güterbahnhof: Bilder, Trog, Kran und Zug. Namen, Lagen und Punkte nach gueterbahnhof/bilder.md.

/// <summary>Bilder und Punkte je Richtung. Alle Punkte in Spieleinheiten ab der linken oberen Ecke des Gebäudes.</summary>
public sealed class FreightArt
{
    public static readonly FreightArt[] Of = Enum.GetValues<Dir>().Select(d => new FreightArt(d)).ToArray();

    public readonly Sprite Body, Shadow, Portal, Crane, Train, TrainShadow, Light;
    /// <summary>Ein bis vier Container auf der Rampe, je nachdem, wie voll das Lager der Firma ist.</summary>
    public readonly Sprite[] Boxes;
    /// <summary>Der Zug steht senkrecht im Bild, bei Osten und Westen.</summary>
    public readonly bool Upright;
    /// <summary>Platz des Zugs in der Haltestellung.</summary>
    public readonly Vector2 Stop;
    /// <summary>Flächen für die Ladung auf dem Wagen und im Trog.</summary>
    public readonly Rect2 Wagon, Trough;
    /// <summary>Dahinter ist der Tunnel: bei stehendem Zug eine Höhe im Bild, sonst eine Breite.</summary>
    public readonly float Tunnel;
    /// <summary>Weg des Krans von einem Ende zum anderen.</summary>
    public readonly Vector2 CraneWay;
    /// <summary>So weit fährt der Zug, bis er ganz weg ist.</summary>
    public readonly Vector2 Leave;

    FreightArt(Dir d)
    {
        string name = "gueterbahnhof_" + d switch { Dir.East => "E", Dir.South => "S", Dir.West => "W", _ => "N" };
        Upright = d is Dir.East or Dir.West;
        string train = Upright ? "gueterzug_laengs" : "gueterzug_quer";
        (Body, Shadow, Portal, Crane) = (Atlas.Named(name), Atlas.Named(name + "_schatten"), Atlas.Named(name + "_portal"), Atlas.Named(name + "_kran_0"));
        (Light, Boxes) = (Atlas.Named(name + "_licht"), Enumerable.Range(1, 4).Select(i => Atlas.Named($"{name}_kisten_{i}")).ToArray());
        (Train, TrainShadow) = (Atlas.Named(train), Atlas.Named(train + "_schatten"));
        static Rect2 Area(float x0, float y0, float x1, float y1) => new(x0, y0, x1 - x0, y1 - y0);
        (Stop, Wagon, Trough, Tunnel, CraneWay) = d switch
        {
            Dir.East => (new Vector2(192, 0), Area(220, 111, 292, 209), Area(27, 3, 88, 237), 3f, new Vector2(0, 120)),
            Dir.West => (new(0, 0), Area(28, 111, 100, 209), Area(232, 3, 293, 237), 3f, new(0, 120)),
            Dir.South => (new(0, 150), Area(32, 156, 157, 212), Area(10, 16, 310, 64), 275f, new(154, 0)),
            _ => (new(0, 0), Area(32, 6, 157, 62), Area(10, 176, 310, 224), 275f, new(154, 0)),
        };
        var at = Stop + Train.Offset;
        Leave = Upright ? new(0, Tunnel - at.Y - Train.Source.Size.Y * Atlas.Scale) : new(Tunnel - at.X, 0);
    }

    /// <summary>Schneidet weg, was schon im Tunnel ist. Null, wenn nichts übrig bleibt.</summary>
    public Sprite? Outside(in Sprite s, Vector2 at)
    {
        var (from, size) = (s.Source.Position, s.Source.Size);
        if (Upright)
        {
            float cut = Math.Max(0, (Tunnel - at.Y - s.Offset.Y) / Atlas.Scale);
            return cut >= size.Y ? null : new Sprite(new Rect2(from + new Vector2(0, cut), size - new Vector2(0, cut)), s.Offset + new Vector2(0, cut * Atlas.Scale));
        }
        float left = Math.Min(size.X, (Tunnel - at.X - s.Offset.X) / Atlas.Scale);
        return left <= 0 ? null : new Sprite(new Rect2(from, new Vector2(left, size.Y)), s.Offset);
    }

    /// <summary>Wo der Zug steht, 0 = am Bahnhof, 1 = ganz im Tunnel. Er fährt langsam an und kommt langsam zum Stehen.</summary>
    public static float WayOf(float trip)
    {
        const float leave = FreightRules.LeaveTicks, back = 70, whole = FreightRules.LeaveTicks + FreightRules.ReturnTicks;
        if (trip <= 0) return 0;
        float left = trip < leave ? trip / leave : trip > whole - back ? (whole - trip) / back : 1;
        return Mathf.Clamp(left * left, 0, 1);
    }
}

public partial class WorldView
{
    const int WagonPlaces = 12, TroughPlaces = 18;

    /// <summary>Der Kran fährt je Stück ein Stück weiter und steht still, sobald nichts mehr zu laden ist.</summary>
    sealed class CraneLook { public float Way, Owed; public int Seen; }
    readonly Dictionary<FreightYard, CraneLook> _cranes = new();

    void StepFreight(float delta)
    {
        if (_cranes.Count > Sim.FreightYards.Count) foreach (var gone in _cranes.Keys.Except(Sim.FreightYards).ToArray()) _cranes.Remove(gone);
        if (Main.Stopped) return;
        foreach (var f in Sim.FreightYards)
        {
            if (!_cranes.TryGetValue(f, out var c)) _cranes[f] = c = new CraneLook { Seen = Count(f) };
            int now = Count(f);
            c.Owed = Math.Min(0.5f, c.Owed + Math.Max(0, now - c.Seen) * 0.125f);
            c.Seen = now;
            float step = Math.Min(c.Owed, delta * 0.3f);
            c.Way = (c.Way + step) % 1; c.Owed -= step;
        }
        static int Count(FreightYard f) { int n = 0; foreach (var p in FreightRules.Parts) n += f.WagonOf(p.Item); return n; }
    }

    void DrawFreight(Vector2 o, Dir dir, FreightYard? f)
    {
        var art = FreightArt.Of[(int)dir];
        Pic(art.Body, o);
        if (f is { Power: > 0 }) Pic(art.Light, o, _daylight.Bright);
        float stock = 0;
        if (f != null) foreach (var p in FreightRules.Parts) stock += (float)Sim.Realm.Depot.CountOf(p.Item) / p.Cap;
        if (stock > 0) Pic(art.Boxes[Math.Clamp(Mathf.CeilToInt(stock / FreightRules.Parts.Length * 4) - 1, 0, 3)], o);
        if (f != null) DrawLoad(o, art.Trough, art.Upright ? 2 : 9, art.Upright ? 9 : 2, p => (float)f.TroughOf(p.Item) / p.Room, TroughPlaces, null);
        float way = f == null ? 0 : FreightArt.WayOf(f.Away ? f.Trip - 1 + Main.Alpha : 0);
        var train = o + art.Stop + art.Leave * way;
        void Cut(in Sprite s, Vector2 at) { if (art.Outside(s, at - o) is { } rest) Pic(rest, at); }
        Cut(art.TrainShadow, train); Cut(art.Train, train);
        if (f is { Loaded: > 0 }) DrawLoad(o + art.Leave * way, art.Wagon, art.Upright ? 3 : 4, art.Upright ? 4 : 3, p => (float)f.WagonOf(p.Item) * p.Weight / FreightRules.WagonRoom, WagonPlaces, (s, at) => Cut(s, at));
        Pic(art.Portal, o);
        float crane = f != null && _cranes.TryGetValue(f, out var look) ? 0.5f - 0.5f * Mathf.Cos(look.Way * Mathf.Tau) : 0;
        Pic(art.Crane, o + art.CraneWay * crane);
    }

    /// <summary>Legt Teile auf feste Plätze, Reihe für Reihe. Jede Sorte bekommt so viele Plätze, wie sie Raum braucht.</summary>
    void DrawLoad(Vector2 o, Rect2 area, int across, int down, Func<FreightPart, float> share, int places, Action<Sprite, Vector2>? draw)
    {
        float all = 0; foreach (var p in FreightRules.Parts) all += share(p);
        if (all <= 0) return;
        int shown = Math.Clamp(Mathf.CeilToInt(Math.Min(1, all) * places - 0.01f), 1, places), k = 0; float until = 0;
        foreach (var p in FreightRules.Parts)
        {
            if (share(p) <= 0) continue;
            until += share(p) / all * shown;
            for (bool first = true; k < shown && (first || k + 0.5f < until); k++, first = false)
            {
                var c = o + area.Position + new Vector2(area.Size.X * (k % across + 0.5f) / across, area.Size.Y * (k / across + 0.5f) / down);
                if (draw == null) { DrawItem(p.Item, c); continue; }
                draw(Atlas.ItemShadow[(int)p.Item], c - CellHalf); draw(Atlas.Item[(int)p.Item], c - CellHalf);
            }
        }
    }
}

public partial class Hud
{
    static string PartName(ItemType t) => Catalog.Of(t).Name;
    /// <summary>„340 kg“ oder „12“, bei Teilen, die in Stück zählen.</summary>
    internal static string PartCount(ItemType t, long n) => Catalog.Of(t).Pieces ? $"{n:N0}" : Units.Mass(n);
    /// <summary>Teile, die man schon machen kann oder schon hat. Von anderen verrät der Bahnhof nichts.</summary>
    internal static IEnumerable<FreightPart> KnownParts(World w) => FreightRules.Parts.Where(p => w.Realm.Depot.CameOf(p.Item) > 0 || w.FreightYards.Any(f => f.TroughOf(p.Item) + f.WagonOf(p.Item) > 0) || WorksSpec.All.Any(s => s.Recipes.Any(r => r.Out == p.Item) && w.StateOf(s.Kind) == BuildState.Free));
    static string FullParts(World w) => string.Join(", ", FreightRules.Parts.Where(p => w.DepotRoomFor(p.Item) <= 0).Select(p => Low(PartName(p.Item))));

    string? FreightProblem(FreightYard f) => PowerProblem(f, f.Power);

    TipCard.Content FreightTip(FreightYard f)
    {
        var sim = Main.Sim; long worth = sim.Realm.Depot.Value; string full = FullParts(sim);
        return new(f.Away ? T("Zug ist unterwegs") : f.Loaded == 0 ? T("Zug ist leer") : T($"Zug zu {Math.Max(1, f.Filled * 100):0} % voll"),
            full != "" ? T($"Lager voll: {full}") : worth > 0 ? T($"im Lager Teile für {worth:N0} $") : "", FreightProblem(f));
    }

    List<DetailPanel.Row> FreightRows(FreightYard f)
    {
        var sim = Main.Sim; var depot = sim.Realm.Depot; int here = sim.Regions.Active;
        var rows = new List<DetailPanel.Row>();
        void Pair(string word, string value) => rows.Add(new(DetailPanel.Kind.Pair, word, value));
        void Line() => rows.Add(new(DetailPanel.Kind.Line));
        string? wrong = FreightProblem(f);
        rows.Add(new(DetailPanel.Kind.Head, Catalog.Of(f.Kind).Name, wrong ?? (f.Away ? T("der Zug ist unterwegs") : f.Working ? T("lädt", "Zug") : f.Loaded > 0 ? T("wartet auf mehr") : T("wartet auf Teile")), wrong != null, Icon: Catalog.Of(f.Kind).Icon));
        Line();
        rows.Add(new(DetailPanel.Kind.Bar, "", "", false, f.Filled));
        Pair(T("Zug"), T($"{f.Filled * 100:0} % voll"));
        Pair(T("fährt spätestens in"), f.Away || f.Loaded == 0 ? "–" : T($"{(FreightRules.WaitTicks - f.Waited) / World.TicksPerSecond} s"));
        Line();
        rows.Add(new(DetailPanel.Kind.Title, T("Lager der Firma")));
        var known = KnownParts(sim).ToList();
        foreach (var p in known) Pair(PartName(p.Item), T($"{PartCount(p.Item, depot.CountOf(p.Item))} von {PartCount(p.Item, p.Cap)}"));
        if (known.Count == 0) rows.Add(new(DetailPanel.Kind.Text, "", T("Der Bahnhof nimmt Teile aus Fabriken, zum Beispiel Stahl.")));
        Pair(T("zusammen wert"), T($"{depot.Value:N0} $"));
        long mine = depot.ValuePerMinute(here), others = sim.Regions.Idle.Sum(r => depot.ValuePerMinute(r.Place));
        Pair(T("von hier kommt im Schnitt"), T($"{mine:N0} $ pro Minute"));
        if (others > 0) Pair(T("aus anderen Regionen"), T($"{others:N0} $ pro Minute"));
        Line();
        Pair(T("bekommt Strom"), Units.Filled(FreightRules.Kw * f.Power / 100, FreightRules.Kw, power: true));
        Line();
        rows.Add(new(DetailPanel.Kind.Text, "", T("Baust du auf der Landkarte, bezahlt das Lager von selbst einen Teil des Preises.")));
        rows.Add(new(DetailPanel.Kind.Button, T("Verlauf"), Press: () => OpenOverview(Overview.Page.Depot)));
        return rows;
    }
}

public partial class Overview
{
    static readonly Color[] PartColors = [Light, Blue, Ochre, Violet, Rose, Green, Rust, Pale];

    /// <summary>Lager der Firma: was darin liegt, was die Züge brachten und was beim Bauen davon verbraucht wurde.</summary>
    void ShowDepot()
    {
        var depot = Sim.Realm.Depot;
        double[] stock = Values("teile.lager"), came = PerMinute("teile.geliefert"), used = PerMinute("teile.verbaut");
        _chart.Title = T("Teile im Lager");
        _chart.YTitle = T("Wert in $");
        _caption.Text = T("Züge füllen das Lager, Bauen auf der Landkarte leert es.");
        _chart.Areas = [new("", Ochre, stock, 0.16f)];
        _chart.Lines = [new("", Ochre, stock, 1)];
        _chart.Tip = i => (Ago(_spans[i].From, _spans[i].To), [new(T("im Lager"), T($"{stock[i]:N0} $"), Ochre, Swatch.Fill), new(T("geliefert"), T($"{came[i]:N0} $ pro min"), Blue, Swatch.None), new(T("verbaut"), T($"{used[i]:N0} $ pro min"), Rose, Swatch.None)], null);

        Heads(T("im Lager"), T("geliefert"), T("verbaut"), T("ein Stück ersetzt"));
        int k = 0;
        foreach (var p in Hud.KnownParts(Sim))
        {
            var row = AddRow(Catalog.Of(p.Item).Name, PartColors[k++ % PartColors.Length], Swatch.None, $"{Hud.PartCount(p.Item, depot.CountOf(p.Item))}", Hud.PartCount(p.Item, depot.CameOf(p.Item)), Hud.PartCount(p.Item, depot.UsedOf(p.Item) - depot.BackOf(p.Item)), T($"{p.Value:N0} $"));
            row.ShowBar(0, (float)depot.CountOf(p.Item) / p.Cap);
        }
        AddRow(T("Zusammen wert"), Ochre, Swatch.Fill, T($"{depot.Value:N0} $"), T($"{depot.CameValue:N0} $"), T($"{depot.UsedValue - FreightRules.Parts.Sum(p => p.Value * depot.BackOf(p.Item)):N0} $"), "");
        double[] PerMinute(string id) => _spans.Select(s => Log.Value(id, s) * 60.0 / s.Seconds).ToArray();
    }
}
