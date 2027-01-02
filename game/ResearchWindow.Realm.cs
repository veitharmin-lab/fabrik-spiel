using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Forschung für Land, Kontinent und Planet. Jede Ebene hat vier Zweige mit vier Stufen, von links nach rechts. Oben schaltet man zwischen den Ebenen um.
public partial class ResearchWindow
{
    static readonly Vector2 Start = new(104, 392);
    const float Trunk = 206;
    static Vector2 PlaceOf(RealmTechInfo t) => new(346 + 206 * t.Step, 98 + 188 * (int)t.Branch);

    static readonly TextList From = ["Industriegebieten", "Feriengebieten", "Rechengebieten", "Wohngebieten"];

    static string PictureOf(RealmTechInfo t) => t.Frees.Length > 0 ? $"ebene_{t.Frees[0].Spec().Id}" : t.Tech switch
    {
        RealmTech.FossilTwo => "ebene_kohle", RealmTech.FossilThree => "ebene_gas", RealmTech.GreenTwo => "ebene_wind", RealmTech.GreenPower => "ebene_solar", RealmTech.GreenThree => "ebene_wasser",
        RealmTech.Institutes or RealmTech.Exchange => "ebene_institut", RealmTech.Restart or RealmTech.NuclearThree or RealmTech.StrongCores => "ebene_atom",
        RealmTech.StoreTwo => "ebene_batterie", RealmTech.LineThree or RealmTech.CheapLines or RealmTech.StormProof => "symbol_fernmast", RealmTech.StoreThree or RealmTech.HugeStores => "ebene_wasserstoff",
        RealmTech.Exhaust => "ebene_algen", RealmTech.HotSteam => "symbol_kraftwerk2", RealmTech.DeepMining => "symbol_mine", RealmTech.GreenGrid => "ebene_wind",
        RealmTech.Superconductor or RealmTech.SeaCables or RealmTech.ThickLines => "symbol_kabel", RealmTech.BigStores => "ebene_pumpspeicher", RealmTech.CheapBuild => "symbol_firma",
        RealmTech.Prefab => "symbol_montagehalle", RealmTech.BoomTowns => "symbol_haus_hell", RealmTech.ThirdCopy => "ebene_bauplan", RealmTech.GreenWorld => "ebene_solar",
        RealmTech.HighWinds => "ebene_drachen", RealmTech.GreenPeak => "ebene_aufwind", RealmTech.Shielding => "ebene_empfang", RealmTech.FastIgnition => "ebene_fusion",
        _ => "ebene_umspannwerk",
    };
    static string SignOf(Layer? l) => l switch { Layer.Country => "zeichen_land", Layer.Continent => "zeichen_kontinent", Layer.Planet => "zeichen_planet", _ => "zeichen_region" };

    /// <summary>Welcher Baum offen ist, null = der von der Fabrik.</summary>
    Layer? _on;
    RealmTech _step;
    readonly List<(Layer? Layer, Button Button)> _layers = new();
    Tree _map = null!;
    TextureRect _sign = null!;
    readonly List<(RealmTechInfo Info, TechNode Node)> _steps = new();

    Control BuildLayers()
    {
        var row = Box<HBoxContainer>(8);
        row.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        foreach (var l in new Layer?[] { null, Layer.Country, Layer.Continent, Layer.Planet })
        {
            var b = Hud.MakeButton(new Vector2(0, 48));
            (b.SizeFlagsVertical, b.ToggleMode, b.ThemeTypeVariation) = (SizeFlags.ShrinkCenter, true, UiTheme.ToolButton);
            (b.Text, b.Icon) = (l is { } layer ? Layers.Of(layer).Name : T("Region"), UiTheme.Picture(SignOf(l)));
            b.Pressed += () => { PickLayer(l); Refresh(); };
            _layers.Add((l, b));
            row.AddChild(b);
        }
        return row;
    }

    Control BuildRealm()
    {
        _map = new Tree { Visible = false };
        foreach (var t in RealmTree.All)
        {
            var at = PlaceOf(t); var before = t.Step > 0 ? RealmTree.In(t.Layer, t.Branch)[t.Step - 1] : null;
            _steps.Add((t, _map.Add((int)t.Tech, before == null ? -1 : (int)before.Tech, before != null ? [PlaceOf(before), at] : [Start, new(Trunk, Start.Y), new(Trunk, at.Y), at], t.Name, PictureOf(t), Kinds[(int)t.Kind].color, () => { _step = t.Tech; Refresh(); }, 196)));
        }
        foreach (var branch in Enum.GetValues<RealmBranch>())
        {
            var name = Text(branch.Name(), 18, UiTheme.Muted, false);
            name.Position = new Vector2(Trunk + 12, 98 + 188 * (int)branch - 34);
            _map.AddChild(name);
        }
        var core = new Panel { Position = Start - new Vector2(Core, Core) / 2, Size = new Vector2(Core, Core), MouseFilter = MouseFilterEnum.Ignore };
        core.AddThemeStyleboxOverride("panel", UiTheme.Key("knopf_gedrueckt"));
        _map.AddChild(core);
        core.AddChild(_sign = new TextureRect { Position = new Vector2(20, 17), Size = new Vector2(Core - 40, Core - 40), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TextureFilter = TextureFilterEnum.Nearest, MouseFilter = MouseFilterEnum.Ignore });
        _map.Done();
        return _map;
    }

    /// <summary>Liegt auch hier jedes Kästchen im Feld, und keines auf einem anderen? Für die Prüfung.</summary>
    internal static bool StepsFit => Layers.All.All(l =>
    {
        var size = new Vector2(Node, Node);
        var all = RealmTree.In(l.Layer).Select(t => new Rect2(PlaceOf(t) - size / 2, size + new Vector2(0, 34))).ToArray();
        return all.All(r => new Rect2(Vector2.Zero, Field).Encloses(r)) && !all.Where((a, i) => all.Take(i).Any(b => a.Intersects(b))).Any();
    });

    int PayableAbove { get { int n = 0; foreach (var b in Sim.Realm.Boards) foreach (var t in RealmTree.In(b.Spec.Layer)) if (Sim.Realm.Research.WhyNot(t.Tech) == ResearchLimit.None) n++; return n; } }

    void PickLayer(Layer? l)
    {
        if (l is { } layer && Sim.Realm[layer] == null) l = null;
        if (l == null && !Sim.LabsFree && Sim.Realm.Top != null) l = Layer.Country;
        _on = l;
        _tree.Visible = l == null; _map.Visible = l != null;
        if (l is not { } now) return;
        _sign.Texture = UiTheme.Picture(SignOf(l));
        // Zuerst, was man bezahlen kann, sonst die billigste offene Stufe
        var research = Sim.Realm.Research;
        if (RealmTree.Of(_step).Layer == now && research.StateOf(_step) is RealmTechState.Ready or RealmTechState.Open) return;
        var open = RealmTree.In(now).Where(t => research.StateOf(t.Tech) is RealmTechState.Ready or RealmTechState.Open).OrderByDescending(t => research.StateOf(t.Tech)).ThenBy(t => research.Cost(t.Tech).Points).ToList();
        _step = open.Count > 0 ? open[0].Tech : RealmTree.In(now, RealmBranch.Industry)[0].Tech;
    }

    void ShowLayers()
    {
        foreach (var (l, b) in _layers)
        {
            b.Visible = Sim.Realm.Top != null && (l is { } layer ? Sim.Realm[layer] != null : Sim.LabsFree); // ohne Land gibt es nichts umzuschalten
            b.SetPressedNoSignal(l == _on);
        }
    }

    void ShowRealm(Layer l)
    {
        var research = Sim.Realm.Research;
        _points.Text = $"{research.Points(l):N0}";
        double rate = research.PointsPerMinute(l);
        _rate.Text = rate >= 0.5 ? T($"+{rate:N0} pro Minute") : "";
        for (int i = 0; i < Kinds.Length; i++)
        {
            _probes[i].Text = $"{research.ProbesOf(l, (Probe)i):N0}";
            _probes[i].GetParent<Control>().Visible = true;
        }
        foreach (var (info, n) in _steps)
        {
            if (info.Layer != l) { n.Show(TechState.Hidden, false, 0, ""); continue; }
            var (p, q) = research.Cost(info.Tech); bool known = research.Knows(info.Tech);
            n.Show(Seen(research.StateOf(info.Tech)), info.Tech == _step, Paid(research.Points(l), p, research.ProbesOf(l, info.Kind), q), known ? T("Erforscht") : PriceOf(p, info.Kind, q));
        }
        _map.Show((int)_step, rate > 0);

        var t = RealmTree.Of(_step);
        var kind = Kinds[(int)t.Kind];
        var (points, probes) = research.Cost(_step);
        var why = research.WhyNot(_step); bool done = why == ResearchLimit.Done;
        ShowPage(l, (int)_step, Seen(research.StateOf(_step)), () => PageOf(l, _step));
        _book.Visible = false; // das Lexikon kennt bisher nur die Region
        _costs.Visible = !done;
        _pointCost.Show("forschungspunkte", T("Forschungspunkte"), research.Points(l), done ? 0 : points);
        _probeCost.Show(kind.picture, T(kind.name), research.ProbesOf(l, t.Kind), done ? 0 : probes);
        _note.Text = done || why == ResearchLimit.EarlierFirst ? ""
            : !Sim.Realm[l]!.Stations.Any(s => s.Kind == StationKind.Institute) ? T("Forschungspunkte kommen aus Instituten. Du findest sie in der Bauleiste unter Netz.")
            : Join(research.Points(l) < points && research.PointsPerMinute(l) == 0 ? T("Deine Institute stehen gerade still.") : Wait(research.MinutesUntil(_step)),
                research.ProbesOf(l, t.Kind) < probes ? T($"{T(kind.name)} kommen aus {From[(int)t.Kind]}. Je mehr Kunden dort bei dir sind, desto schneller.")
                : points < t.Points ? T("Deine Fabrik kennt sich hier schon aus, deshalb kostet es nur die Hälfte.") : "");
        _note.Visible = _note.Text != "";
        _do.Text = done ? T("Erforscht") : T("Erforschen");
        _do.Disabled = why != ResearchLimit.None;
    }

    static TechState Seen(RealmTechState s) => s switch { RealmTechState.Done => TechState.Done, RealmTechState.Open or RealmTechState.Ready => TechState.Open, RealmTechState.Next => TechState.Next, RealmTechState.Dark => TechState.Dark, _ => TechState.Hidden };
}
