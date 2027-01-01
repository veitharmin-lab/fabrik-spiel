using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Klick auf ein Band: welche Güter auf dem umrandeten Abschnitt fahren und wie viel davon am Ende ankommt. Gezählt wird in sim/Routes.cs.
public partial class Hud
{
    /// <summary>Auf einer Brücke die obere der beiden Bahnen.</summary>
    bool _overLane;
    readonly RouteWatch _watch = new();

    /// <summary>Der Bandabschnitt, dessen Werte offen sind. Er bleibt umrandet, solange das Fenster da ist.</summary>
    internal Route? DetailRoute { get; private set; }

    /// <summary>Öffnet die Übersicht zu einem Band. Noch ein Klick auf denselben Abschnitt schließt sie.</summary>
    public void ShowRoute(Entity on, bool over)
    {
        bool again = DetailRoute != null && DetailRoute.Same(Route.At(Main.Sim, on, over));
        ShowDetail(null);
        if (again) return;
        (Detail, _overLane) = (on, over);
        _upgradesOpen = _catalogOpen = false;
        FindRoute();
    }

    /// <summary>Gebaut und abgerissen wird jederzeit, deshalb in jedem Bild neu.</summary>
    void FindRoute()
    {
        DetailRoute = Detail is Belt or Crossing ? Route.At(Main.Sim, Detail, _overLane) : null;
        if (DetailRoute != null) _watch.Follow(Main.Sim, DetailRoute);
    }

    /// <summary>Nach jedem Tick: merkt sich, was am Ende des Abschnitts ankam.</summary>
    internal void AfterTick() { if (DetailRoute != null) _watch.Look(Main.Sim); }

    void RouteRows(List<DetailPanel.Row> rows)
    {
        var (sim, route) = (Main.Sim, DetailRoute!);
        var load = _watch.Read(sim);
        void Pair(string word, string value) => rows.Add(new(DetailPanel.Kind.Pair, word, value));
        string state = load.Full ? T("voll ausgelastet") : load is { PerSecond: 0, Goods.Length: 0 } ? T("leer") : !load.Moves && load.PerSecond == 0 ? T("steht")
            : load.Queued > 0 ? T($"staut sich auf {Units.Length(load.Queued)}") : T("läuft");
        var item = Catalog.Of(EntityKind.Belt);
        rows.Add(new(DetailPanel.Kind.Head, item.Name, state, Icon: item.Icon)); rows.Add(new(DetailPanel.Kind.Line));
        rows.Add(new(DetailPanel.Kind.Bar, At: load.PerSecond / sim.BeltMaxRate));
        Pair(T("trägt"), Units.Rate(load.PerSecond, sim.BeltMaxRate));
        Pair(T("Länge"), Units.Length(route.Pieces.Count));
        Pair(T("führt zu"), route.EndOf(sim) switch { null => T("nichts"), Belt or Crossing => T("einem anderen Band"), City c => c.Name, var e => Catalog.Of(e.Kind).Name });
        if (load.Goods.Length == 0) return;
        rows.Add(new(DetailPanel.Kind.Line));
        double rest = Math.Round(load.PerSecond, 2) - load.Goods.Sum(g => Math.Round(g.PerSecond, 2)); // gerundet gehen die Zeilen sonst nicht immer auf
        var most = load.Goods.MaxBy(g => g.PerSecond);
        foreach (var g in load.Goods) rows.Add(new(DetailPanel.Kind.Good, Catalog.Of(g.Item).Name, Much(g == most ? g with { PerSecond = g.PerSecond + rest } : g), Picture: PictureOf(g.Item)));
    }

    /// <summary>„1,5 kg/s“, und wenn am Ende nichts davon ankommt, wie viel auf dem Band wartet.</summary>
    static string Much(RouteGood g)
    {
        bool pieces = Catalog.Of(g.Item).Pieces;
        if (g.PerSecond > 0) return pieces ? T($"{g.PerSecond * 60:0.#}/min") : Units.Rate(g.PerSecond);
        return pieces ? T($"{g.Lying} auf dem Band") : T($"{Units.Mass(g.Lying)} auf dem Band");
    }

    static readonly Dictionary<ItemType, Texture2D> Pictures = new();
    /// <summary>So, wie es auf dem Band liegt.</summary>
    static Texture2D PictureOf(ItemType t)
    {
        if (!Pictures.TryGetValue(t, out var p)) Pictures[t] = p = new AtlasTexture { Atlas = Atlas.Texture, Region = Atlas.Item[(int)t].Source, FilterClip = true };
        return p;
    }
}
