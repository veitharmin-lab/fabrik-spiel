using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Fenster „Übersicht“: das ganze Spiel in Graphen und Tabellen, live. Aufbau nach ui/uebersicht/uebersicht.md.
/// Die Zahlen kommen aus World.History. Ein neuer Reiter ist ein Eintrag in Pages und eine Methode, die Graph und Zeilen füllt.
/// </summary>
public partial class Overview : PanelContainer
{
    public enum Page { Power, Resources, Money, Cities, Depot, Charts }

    public required Main Main;
    public required Action Closed;
    World Sim => Main.Sim;
    History Log => Sim.History;

    static readonly (Page page, string name)[] Pages = [(Page.Power, "Strom"), (Page.Resources, "Rohstoffe"), (Page.Money, "Geld"), (Page.Cities, "Städte"), (Page.Depot, "Lager"), (Page.Charts, "Diagramme")];
    /// <summary>Zeiträume in Sekunden, 0 = alles.</summary>
    static readonly (int seconds, string name)[] Ranges = [(60, "1 min"), (600, "10 min"), (3600, "1 Std"), (0, "Alles")];

    // Auch bei Farbenblindheit unterscheidbar. Farben gehören zur Sache und wechseln nie
    internal static readonly Color Ochre = new("b98528"), Blue = new("58a6e0"), Violet = new("7f58b8"), Rose = new("c85f7f"), Light = new("d5d3c8"), Off = new("949b9b"), Rust = new("a5503c"), Green = new("6f9a72"), Pale = new("b9b0d6"), Amber = new("d98c4a"), Sand = new("c9b78f"), Glass = new("86b5ac"), Slate = new("7d8aa0"), Crude = new("9c7440"), Ash = new("6f8c8f"), Deal = new("35a79c");
    static readonly Color[] CityColors = [Ochre, Blue, Violet, Rose];
    const float Faded = 0.28f, Solid = 0.82f;

    Page _page;
    int _range = 1;
    bool _tight;
    int _picked = -1; // angeklickte Zeile
    long _shown = -1; // Spielsekunde, die gerade zu sehen ist
    readonly Button[] _tabs = new Button[Pages.Length], _times = new Button[Ranges.Length];
    Chart _chart = null!, _second = null!;
    Label _caption = null!, _secondCaption = null!; // unter jedem Diagramm ein Satz, was es aussagt
    Control _plain = null!, _table = null!; // Diagramm und Tabelle der festen Reiter
    FirmCharts _firm = null!;
    ChartBoard _board = null!; // der Reiter „Diagramme“ zum Zusammenstellen
    readonly Label[] _heads = new Label[4];
    readonly List<Row> _rows = [];
    VBoxContainer _rowBox = null!;
    ScrollContainer _scroll = null!;
    Control _headEnd = null!; // hält die Überschriften über den Zahlen, auch neben dem Rollbalken
    const int MostRows = 6; // mehr passt nicht unter die Graphen, dann wird gerollt

    public override void _Ready()
    {
        var margin = new MarginContainer();
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", 6);
        AddChild(margin);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 12);
        margin.AddChild(box);
        box.AddChild(Hud.Head(T("Übersicht"), Closed));

        var bar = new HBoxContainer();
        bar.AddThemeConstantOverride("separation", 8);
        box.AddChild(bar);
        Button Choice(string text, float width, Action pick)
        {
            var b = Hud.MakeButton(new Vector2(width, 52));
            b.ToggleMode = true;
            b.ThemeTypeVariation = UiTheme.ToolButton;
            b.Text = text;
            b.Pressed += () => { pick(); Refresh(); };
            bar.AddChild(b);
            return b;
        }
        for (int i = 0; i < Pages.Length; i++) { var page = Pages[i].page; _tabs[i] = Choice(T(Pages[i].name), 152, () => { if (_page != page) _picked = -1; _page = page; }); }
        bar.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        for (int i = 0; i < Ranges.Length; i++) { int mine = i; _times[i] = Choice(T(Ranges[i].name), 104, () => _range = mine); }

        var charts = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        charts.AddThemeConstantOverride("separation", 20);
        box.AddChild(charts);
        _plain = charts;
        Label Under(Chart chart)
        {
            var both = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            both.AddThemeConstantOverride("separation", 6);
            chart.SizeFlagsVertical = SizeFlags.ExpandFill;
            var text = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
            text.AddThemeFontSizeOverride("font_size", 18);
            both.AddChild(chart); both.AddChild(text); charts.AddChild(both);
            return text;
        }
        _caption = Under(_chart = new Chart());
        _secondCaption = Under(_second = new Chart { NamesAtEnd = false });
        _firm = new FirmCharts(() => Sim);
        box.AddChild(_board = new ChartBoard("uebersicht", _firm.Modules(), FirmCharts.Standard));

        var table = new VBoxContainer { CustomMinimumSize = new Vector2(0, 34 + 5 * Row.Height) };
        table.AddThemeConstantOverride("separation", 0);
        box.AddChild(_table = table);
        var head = new HBoxContainer { CustomMinimumSize = new Vector2(0, 32) };
        head.AddThemeConstantOverride("separation", 0);
        head.AddChild(new Control { CustomMinimumSize = new Vector2(Row.NameWidth, 0) });
        for (int i = 0; i < _heads.Length; i++) head.AddChild(_heads[i] = Row.Cell());
        head.AddChild(_headEnd = new Control());
        table.AddChild(head);
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        table.AddChild(_scroll);
        _scroll.AddChild(_rowBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _rowBox.AddThemeConstantOverride("separation", 0);
        Visible = false;
    }

    /// <summary>Öffnet den Reiter oder schließt das Fenster, wenn er schon offen ist.</summary>
    public void Toggle(Page page)
    {
        if (Visible && _page == page) { Visible = false; return; }
        if (_page != page) _picked = -1;
        _page = page;
        Visible = true;
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        var room = GetParent<Control>().Size;
        Size = new Vector2(Math.Min(1520, room.X - 32), Math.Min(856, room.Y - 32));
        Position = ((room - Size) / 2).Round();
        bool tight = room.X - 32 < 1440; // alle Reiter nebeneinander, auch mit großer Oberfläche
        if (tight != _tight)
        {
            _tight = tight;
            foreach (var b in _tabs) b.CustomMinimumSize = new Vector2(tight ? 124 : 152, 52);
            foreach (var b in _times) b.CustomMinimumSize = new Vector2(tight ? 84 : 104, 52);
        }
        if (_shown != Log.Seconds) Refresh();
    }

    void Refresh()
    {
        _shown = Log.Seconds;
        for (int i = 0; i < _tabs.Length; i++) { _tabs[i].SetPressedNoSignal(Pages[i].page == _page); _tabs[i].Visible = Pages[i].page != Page.Depot || Sim.Realm.Depot.Known || Sim.FreightYards.Count > 0; }
        for (int i = 0; i < _times.Length; i++) _times[i].SetPressedNoSignal(i == _range);
        bool own = _page == Page.Charts;
        (_plain.Visible, _table.Visible, _board.Visible) = (!own, !own, own);
        _second.GetParent<Control>().Visible = _page == Page.Money;
        _chart.NamesAtEnd = _page != Page.Money;
        _used = 0;
        _time = new(Log, Ranges[_range].seconds);
        if (own) { _firm.Prepare(_time); _board.Refresh(); return; }
        Reset(_chart);
        switch (_page)
        {
            case Page.Power: ShowPower(); break;
            case Page.Resources: ShowResources(); break;
            case Page.Money: ShowMoney(); break;
            case Page.Cities: ShowCities(); break;
            case Page.Depot: ShowDepot(); break;
        }
        for (int i = 0; i < _rows.Count; i++) { _rows[i].Visible = i < _used; _rows[i].Picked = i == _picked; }
        _scroll.CustomMinimumSize = new Vector2(0, Math.Min(_used, MostRows) * Row.Height);
        _headEnd.CustomMinimumSize = new Vector2(Row.Side + (_used > MostRows ? _scroll.GetVScrollBar().GetCombinedMinimumSize().X : 0), 0);
        _chart.Update();
        if (_page == Page.Money) _second.Update();
    }

    // ---- Zeit und Zahlen, siehe ChartTime ----

    ChartTime _time = null!;
    List<History.Span> _spans => _time.Spans;
    bool All => _time.All;
    long From => _time.From;
    string InRange => T($"in {T(Ranges[_range].name)}", "Zeitraum");

    void Reset(Chart c, IEnumerable<(long, long)>? times = null) => _time.Reset(c, c == _chart && _page != Page.Money ? 6 : 4, times);

    string Ago(long from, long to) => _time.Ago(from, to);
    static string Long(long s) => ChartTime.Long(s);
    double[] Values(string id) => _time.Values(id);
    long Sum(string id) => _time.Sum(id);
    double Mean(string id) { var known = _spans.Where(s => Log.Knows(id, s)).ToList(); return known.Count == 0 ? 0 : known.Sum(s => (double)Log.Value(id, s) * s.Seconds) / known.Sum(s => s.Seconds); }
    double Most(string id) => _spans.Count == 0 ? 0 : _spans.Max(s => Log.Value(id, s));
    double[] Rate(string id) => _time.Rate(id);

    float Strength(int row, float full = 1) => _picked < 0 || _picked == row ? full : Faded;

    static void PowerScale(Chart c, IEnumerable<double> values) => (c.YTitle, c.UnitSize) = DealCharts.PowerTitle(T("Leistung"), values);
    /// <summary>Ab 5 Millionen kürzer, sonst passen die Zahlen nicht mehr neben das Bild.</summary>
    static void MoneyScale(Chart c, IEnumerable<double> values) => c.YTitle = DealCharts.Scale(c, values, T("Geld"));

    // ---- Tabelle ----

    int _used;
    void Heads(params string[] names) { for (int i = 0; i < _heads.Length; i++) { _heads[i].Visible = i < names.Length; if (i < names.Length) _heads[i].Text = Up(names[i]); } }
    Row AddRow(string name, Color color, Swatch kind, params string[] cells)
    {
        int mine = _used++;
        if (mine == _rows.Count)
        {
            var added = new Row(() => { _picked = _picked == mine ? -1 : mine; Refresh(); });
            _rows.Add(added); _rowBox.AddChild(added);
        }
        _rows[mine].Show(name, color, kind, cells);
        return _rows[mine];
    }

    // ---- Reiter ----

    void ShowPower()
    {
        double[] can = Values("strom.moeglich"), cities = Values("strom.staedte"), need = Values("strom.bedarf"), own = Values("strom.fabrik"), loss = Values("strom.verlust"), labs = Values("strom.labore"), missing = Values("strom.fehlt");
        int lab = Sim.PointsMade > 0 || Sim.Labs.Count > 0 ? 1 : 0; // Labore stehen erst da, wenn es welche gibt
        // „Städte“ sind hier wie in der oberen Leiste nur die Häuser, Verträge haben ihre eigene Zeile. Nur wo beides gemessen ist
        double[] deals = Values("strom.vertraege"), promised = Values("strom.zugesagt"); bool split = deals.Any(v => v > 0) && !deals.Zip(cities, (d, c) => double.IsNaN(d) && !double.IsNaN(c)).Any(v => v);
        if (split) (cities, need) = (cities.Zip(deals, (c, d) => Math.Max(0, c - d)).ToArray(), need.Zip(promised, (n, p) => Math.Max(0, n - p)).ToArray());
        string towns = !split && (deals.Any(v => v > 0) || Sim.Cities.Any(c => c.Contract != null)) ? T("Städte und Verträge") : T("Städte");
        int deal = split ? 1 : 0, first = 5 + deal + lab; // die Zeile nach „Noch frei“
        _chart.Areas = [new(towns, Ochre, cities, Strength(1, Solid)), .. split ? new Chart.Curve[] { new(T("Verträge"), Deal, deals, Strength(2, Solid)) } : [], new(T("Eigene Fabrik"), Blue, own, Strength(2 + deal, Solid)), .. lab > 0 ? new Chart.Curve[] { new(T("Labore"), Violet, labs, Strength(3 + deal, Solid)) } : [], new(T("Verlust"), Rose, loss, Strength(first - 2, Solid))];
        _chart.Lines = [new(T("Möglich"), Light, can, _picked == first - 1 ? 1 : Strength(0))];
        double[] blown = Values("strom.wind"), coal = Values("strom.kraftwerk1").Zip(Values("strom.kraftwerk2"), Values("strom.kraftwerk3")).Select(k => k.First + k.Second + k.Third).ToArray(), stored = Values("strom.batterie"), sunny = Values("strom.sonne"), sand = Values("strom.sand");
        bool wind = Sim.Turbines.Count > 0 || blown.Any(v => v > 0), sun = Sim.Inverters.Count > 0 || sunny.Any(v => v > 0);
        double[] crude = Values("strom.oel"), diesel = Values("strom.diesel");
        bool oil = Sim.Burners.Any(b => b.Kind == EntityKind.OilPlant) || crude.Any(v => v > 0), motors = Sim.Burners.Any(b => b.Kind == EntityKind.MotorHall) || diesel.Any(v => v > 0), more = wind || sun || oil || motors || Sim.Stores.Count > 0;
        if (wind) _chart.Lines.Add(new(T("Wind"), Green, blown, Strength(first)));
        if (sun) _chart.Lines.Add(new(T("Sonne"), Amber, sunny, Strength(first + (wind ? 1 : 0))));
        if (oil) _chart.Lines.Add(new(T("Öl"), Rust, crude, Strength(first + (wind ? 1 : 0) + (sun ? 1 : 0))));
        if (motors) _chart.Lines.Add(new(T("Diesel"), Slate, diesel, Strength(first + (wind ? 1 : 0) + (sun ? 1 : 0) + (oil ? 1 : 0))));
        _chart.Marks = missing.Select(m => m > 0).ToArray();
        PowerScale(_chart, can);
        _caption.Text = T("Die Flächen zeigen, wohin dein Strom geht. Erreichen sie die helle Linie, ist nichts mehr frei.") + (missing.Any(m => m > 0) ? T(" Wo unten ein oranger Strich steht, bekam mindestens eine Stadt zu wenig.") : "");
        _chart.Tip = i => (Ago(_spans[i].From, _spans[i].To),
        [
            new(T("Möglich"), DealCharts.Kw(can[i]), Light, Swatch.Line),
            new(towns, Units.Power(cities[i], Math.Max(cities[i], need[i])), Ochre, Swatch.Fill),
            .. split ? new Chart.TipLine[] { new(T("Verträge"), Units.Power(deals[i], Math.Max(deals[i], promised[i])), Deal, Swatch.Fill) } : [],
            new(T("Eigene Fabrik"), DealCharts.Kw(own[i]), Blue, Swatch.Fill),
            .. lab > 0 ? new Chart.TipLine[] { new(T("Labore"), DealCharts.Kw(labs[i]), Violet, Swatch.Fill) } : [],
            new(T("Verlust"), DealCharts.Kw(loss[i]), Rose, Swatch.Fill),
            .. wind ? new Chart.TipLine[] { new(T("Wind"), DealCharts.Kw(blown[i]), Green, Swatch.Line) } : [],
            .. sun ? new Chart.TipLine[] { new(T("Sonne"), DealCharts.Kw(sunny[i]), Amber, Swatch.Line) } : [],
            .. oil ? new Chart.TipLine[] { new(T("Öl"), DealCharts.Kw(crude[i]), Rust, Swatch.Line) } : [],
            .. motors ? new Chart.TipLine[] { new(T("Diesel"), DealCharts.Kw(diesel[i]), Slate, Swatch.Line) } : [],
        ], missing[i] == 0 ? null : _spans[i].Seconds > 1 && missing[i] < _spans[i].Seconds ? T($"{Long((long)missing[i])} lang zu wenig Strom") : T("Zu wenig Strom"));

        Heads(T("jetzt"), T("Durchschnitt"), T("Höchstwert"));
        double Peak(string id, double[] v) => _spans.All(s => Log.Knows(id, s)) ? Most(id) : v.Where(x => !double.IsNaN(x)).DefaultIfEmpty().Max();
        void Line(string name, Color c, Swatch kind, string id, int now) => AddRow(name, c, kind, Units.Power(now), Units.Power(Mean("strom." + id)), Units.Power(Most($"strom.{id}.hoch")));
        Line(more ? T("Alle Quellen könnten liefern") : T("Kraftwerke könnten liefern"), Light, Swatch.Line, "moeglich", Sim.PossibleKw);
        if (!split) Line(towns, Ochre, Swatch.Fill, "staedte", Sim.SuppliedKw);
        else
        {
            int now = Sim.Cities.Sum(c => c.Contract?.SuppliedKw ?? 0);
            AddRow(T("Städte"), Ochre, Swatch.Fill, Units.Power(Sim.SuppliedKw - now), Units.Power(Average(cities)), Units.Power(Peak("strom.haeuser.hoch", cities)));
            AddRow(T("Verträge"), Deal, Swatch.Fill, Units.Power(now), Units.Power(Average(deals)), Units.Power(Peak("strom.vertraege.hoch", deals)));
        }
        Line(T("Eigene Fabrik"), Blue, Swatch.Fill, "fabrik", Sim.FactoryKw);
        if (lab > 0) Line(T("Labore"), Violet, Swatch.Fill, "labore", Sim.LabKw);
        Line(T("Verlust in Kabeln"), Rose, Swatch.Fill, "verlust", Sim.LossKw);
        Line(T("Noch frei"), Off, Swatch.Frame, "frei", Sim.FreeKw);
        // Woher der Strom kommt, erst wenn es mehr als Kohle gibt
        if (!more) return;
        double Average(double[] v) { double sum = 0, time = 0; for (int i = 0; i < v.Length; i++) if (!double.IsNaN(v[i])) { sum += v[i] * _spans[i].Seconds; time += _spans[i].Seconds; } return time == 0 ? 0 : sum / time; }
        void From(string name, Color c, Swatch kind, double now, double[] v, string id) => AddRow(name, c, kind, Units.Power(now), Units.Power(Average(v)), Units.Power(Most($"strom.{id}.hoch")));
        if (wind) From(T("Strom aus Wind"), Green, Swatch.Line, Sim.WindKw, blown, "wind");
        if (sun) From(T("Strom aus Sonne"), Amber, Swatch.Line, Sim.SunKw, sunny, "sonne");
        if (oil) From(T("Strom aus Öl"), Rust, Swatch.Line, Sim.OilKw, crude, "oel");
        if (motors) From(T("Strom aus Diesel"), Slate, Swatch.Line, Sim.DieselKw, diesel, "diesel");
        From(T("Strom aus Kohle"), Off, Swatch.None, Sim.Plants.Sum(p => p.LoadKw), coal, "kohle");
        bool cells = Sim.Batteries.Count > 0 || stored.Any(v => v > 0), silos = Sim.SandStores.Count > 0 || sand.Any(v => v > 0);
        if (cells) From(T("Strom aus Batterien"), Off, Swatch.None, Sim.BatteryKw, stored, "batterie");
        if (silos) From(T("Strom aus Sandspeichern"), Off, Swatch.None, Sim.SandKw, sand, "sand");
        if (cells || silos) From(!silos ? T("In Batterien geladen") : !cells ? T("In Sandspeicher geladen") : T("In Speicher geladen"), Off, Swatch.None, Sim.ChargeKw, Values("strom.laden"), "laden");
        if (Sim.SunTowers.Count > 0) From(T("Hitze vom Sonnenturm, als Strom"), Off, Swatch.None, Sim.HeatKw, Values("strom.turm"), "turm");
        if (wind) AddRow(T("Windstärke"), Off, Swatch.None, T($"{Sim.WindPercent} %"), T($"{Mean("wind.staerke"):0} %"), T($"{Most("wind.staerke.hoch"):0} %"));
    }

    void ShowResources()
    {
        // Was es noch nicht gibt, steht auch nicht da
        var all = new (string id, string name, string end, Color color, long total)[]
        {
            ("kohle.abgebaut", T("Kohle abgebaut"), T("Kohle abgebaut"), Blue, Sim.CoalMined), ("kohle.verbrannt", Sim.MadeOf(ItemType.Coke) > 0 ? T("Kohle und Koks verbrannt") : T("Kohle verbrannt"), T("Kohle verbrannt"), Ochre, Sim.CoalBurned - Sim.DustBurned),
            ("staub.verbrannt", T("Kohlenstaub verbrannt"), T("Kohlenstaub"), Violet, Sim.DustBurned), ("kohle.staedte", T("Kohle an Städte"), T("Kohle an Städte"), Rose, Sim.CoalToCities),
            ("eisen.abgebaut", T("Eisenerz abgebaut"), T("Eisenerz"), Rust, Sim.MadeOf(ItemType.IronOre)), ("kupfer.abgebaut", T("Kupfererz abgebaut"), T("Kupfererz"), Green, Sim.MadeOf(ItemType.CopperOre)),
            ("lithium.abgebaut", T("Lithium abgebaut"), T("Lithium"), Pale, Sim.MadeOf(ItemType.Lithium)), ("stahl.gemacht", T("Stahl gemacht"), T("Stahl"), Light, Sim.MadeOf(ItemType.Steel)), ("quarz.abgebaut", T("Quarzsand abgebaut"), T("Quarzsand"), Sand, Sim.MadeOf(ItemType.Quartz)),
            ("glas.gemacht", T("Glas gemacht"), T("Glas"), Glass, Sim.MadeOf(ItemType.Glass)), ("silizium.gemacht", T("Silizium gemacht"), T("Silizium"), Slate, Sim.MadeOf(ItemType.Silicon)),
            ("oel.gefoerdert", T("Rohöl gefördert"), T("Rohöl"), Crude, Sim.MadeOf(ItemType.Oil)), ("koks.gemacht", T("Koks gemacht"), T("Koks"), Ash, Sim.MadeOf(ItemType.Coke)),
            ("kohle.stahl", Sim.MadeOf(ItemType.Silicon) > 0 ? T("Kohle für Stahl und Silizium") : T("Kohle für Stahl"), T("Kohle für Fabriken"), Off, Sim.UsedOf(ItemType.Coal)),
        }.Where((e, i) => i < 2 || e.total > 0).ToArray();
        var rates = all.Select(e => Rate(e.id)).ToArray();
        for (int i = 0; i < all.Length; i++) _chart.Lines.Add(new(all[i].end, all[i].color, rates[i], Strength(i)));
        double most = rates.SelectMany(r => r).Where(v => !double.IsNaN(v)).DefaultIfEmpty().Max();
        (_chart.YTitle, _chart.UnitSize) = most * Units.KgPerPiece >= 999.5 ? (T("Menge in t je Sekunde"), 1000 / Units.KgPerPiece) : (T("Menge in kg je Sekunde"), 1 / Units.KgPerPiece);
        _caption.Text = T("Verbrennst du länger mehr Kohle, als du abbaust, leeren sich die Bunker.");
        _chart.Tip = i => (Ago(_spans[i].From, _spans[i].To), all.Select((e, k) => new Chart.TipLine(e.end, double.IsNaN(rates[k][i]) ? T("nicht gemessen") : Units.Rate(rates[k][i]), e.color, Swatch.Fill)).ToList(), null);

        Heads(All ? [T("jetzt"), T("Durchschnitt"), T("ganzes Spiel")] : [T("jetzt"), T("Durchschnitt"), InRange, T("ganzes Spiel")]);
        for (int i = 0; i < all.Length; i++)
        {
            double mean = _spans.Count == 0 ? 0 : (double)Sum(all[i].id) / _spans.Sum(s => s.Seconds);
            string now = Units.Rate(rates[i].LastOrDefault()), total = Units.Mass(all[i].total);
            if (All) AddRow(all[i].name, all[i].color, Swatch.Fill, now, Units.Rate(mean), total);
            else AddRow(all[i].name, all[i].color, Swatch.Fill, now, Units.Rate(mean), Units.Mass(Sum(all[i].id)), total);
        }
    }

    /// <summary>Breite der Säulen: eine runde Zeit, höchstens sechzig Säulen.</summary>
    static readonly (int seconds, string name)[] Bins =
    [
        (5, "5 Sekunden"), (20, "20 Sekunden"), (60, "Minute"), (300, "5 Minuten"), (600, "10 Minuten"), (1800, "halbe Stunde"), (3600, "Stunde"), (21600, "6 Stunden"), (86400, "24 Stunden"),
    ];

    void ShowMoney()
    {
        var balance = Values("geld.stand");
        _chart.Title = T("Kontostand");
        _caption.Text = T("So viel Geld hast du. Jeder Kauf ist eine Stufe nach unten.");
        _chart.Areas = [new("", Ochre, balance, 0.16f)];
        // Einnahmen neben dem normalen Verkauf und Ausgaben. Jede Zeile erscheint erst, wenn es sie gibt
        var lines = Log.MoneyLines(Sim, _spans);
        var extra = lines.Where(l => !l.Cost).Skip(1).ToArray();
        int cost = 1 + extra.Length, last = lines.Count; // erste Zeile der Ausgaben und Zeile des Kontostands
        _chart.Lines = [new("", Ochre, balance, Strength(last), Steps: true)];
        MoneyScale(_chart, balance);
        _chart.Tip = i => (Ago(_spans[i].From, _spans[i].To), [new(T("Kontostand"), DealCharts.Money(balance[i]), Ochre, Swatch.Fill)], null);

        string[] spent = ["geld.gebaeude", "geld.upgrades", "geld.gehilfen", "geld.strafen", "geld.landkarten"];
        long span = Log.Seconds - From;
        var (bin, word) = Bins.FirstOrDefault(b => span <= b.seconds * 60L, Bins[^1]);
        long first = From / bin, bins = Math.Max(0, (Log.Seconds + bin - 1) / bin - first);
        Reset(_second, Enumerable.Range(0, (int)bins).Select(i => (Math.Max(From, (first + i) * bin), Math.Min(Log.Seconds, (first + i + 1) * bin))));
        double[] Binned(string id) { var sum = new double[bins]; foreach (var s in _spans) sum[Math.Clamp(s.From / bin - first, 0, bins - 1)] += Log.Value(id, s); return sum; }
        var extras = extra.Select(e => Binned(e.Id)).ToArray();
        var costs = spent.Select(Binned).ToArray();
        var income = Binned("geld.verdient");
        // Dieses Geld steckt nicht in geld.verdient. Kosten die Landkarten in einem Abschnitt mehr, als sie bringen, sind es Ausgaben
        for (int k = 0; k < extras.Length; k++) if (extra[k].Id is "geld.landkarten" or "geld.regionen") for (int i = 0; i < bins; i++) income[i] += extras[k][i] = Math.Max(0, extras[k][i]);
        for (int i = 0; i < bins; i++) costs[^1][i] = Math.Max(0, -costs[^1][i]);
        // Abreißen gibt den Kaufpreis zurück. War das mehr, als in dieser Zeit gebaut wurde, kam Geld herein, sonst fehlte es hier, und die Kurve daneben stiege ohne Grund
        var back = costs[0].Select(v => Math.Max(0, -v)).ToArray();
        for (int i = 0; i < bins; i++) { income[i] += back[i]; costs[0][i] = Math.Max(0, costs[0][i]); }
        // Angeklickt bleibt nur diese Art Ausgaben stehen
        var bars = Enumerable.Range(0, (int)bins).Select(i => _picked >= cost && _picked < last ? Math.Max(0, costs[_picked - cost][i]) : Math.Max(0, costs.Sum(c => c[i]))).ToArray();
        bool running = Log.Seconds % bin != 0; // der letzte Abschnitt läuft noch, die Linie endet davor
        _second.Title = T($"Je {T(word)}");
        _secondCaption.Text = T("Liegt die blaue Linie über den roten Säulen, wächst dein Geld.");
        MoneyScale(_second, bars.Concat(income));
        _second.Bars = [new(T("Ausgaben"), Rose, bars, _picked >= 0 && (_picked < cost || _picked == last) ? Faded : 1)];
        _second.Lines = [new(T("Einnahmen"), Blue, running && bins > 1 ? [.. income[..^1], income[^2]] : income, _picked < cost ? 1 : Faded)];
        var times = _second.Times;
        _second.Tip = i =>
        {
            var tips = new List<Chart.TipLine> { new(T("Strom verkauft"), Plus(income[i] - back[i] - extras.Sum(e => e[i])), Blue, Swatch.Line) };
            if (back[i] > 0) tips.Add(new(T("Abriss, Geld zurück"), Plus(back[i]), Blue, Swatch.Line));
            for (int k = 0; k < extras.Length; k++) if (extras[k][i] > 0) tips.Add(new(Short(extra[k].Id), Plus(extras[k][i]), Blue, Swatch.Line));
            for (int k = 0; k < costs.Length; k++) if (costs[k][i] != 0) tips.Add(new(Short(spent[k]), Minus(costs[k][i]), Rose, Swatch.Fill));
            return (Ago(times[i].Item1, times[i].Item2), tips, null);
        };

        Heads(All ? [T("ganzes Spiel")] : [InRange, T("ganzes Spiel")]);
        void Line(string name, Color c, string inRange, string total) { if (All) AddRow(name, c, Swatch.Fill, total); else AddRow(name, c, Swatch.Fill, inRange, total); }
        string Full(string id) => id == "geld.vertraege" ? T("Verträge mit Bonus, abzüglich Strafen") : id == "geld.landkarten" ? T("Landkarten, abzüglich aller Kosten") : Short(id);
        foreach (var l in lines) Line(Full(l.Id), l.Cost ? Rose : Blue, Plus(l.InRange), Plus(l.Total));
        Line(T("Kontostand"), Ochre, Plus(Log.MoneyChange(_spans)), T($"{Sim.Money:N0} $"));
    }
    static string Short(string id) => id switch
    {
        "geld.vertraege" => T("Verträge"), "geld.netz" => T("Übriger Strom"), "geld.level" => T("Neue Stadt-Level"), "geld.landkarten" => T("Landkarten"), "geld.regionen" => T("Andere Regionen"),
        "geld.gebaeude" => T("Gebäude"), "geld.upgrades" => T("Upgrades"), "geld.gehilfen" => T("Gehilfen"), "geld.strafen" => T("Strafen"), _ => T("Strom verkauft"),
    };
    static string Plus(double v) => Minus(-v);
    static string Minus(double v) => v == 0 ? T("0 $") : v < 0 ? T($"+{-v:N0} $") : T($"−{v:N0} $");

    void ShowCities()
    {
        var got = Sim.Cities.Select((_, i) => Values($"stadt{i + 1}.bekommt")).ToArray();
        var need = Sim.Cities.Select((_, i) => Values($"stadt{i + 1}.braucht")).ToArray();
        var since = Sim.Cities.Select((c, i) => Log.TotalOf($"stadt{i + 1}.verdient") > Sum($"stadt{i + 1}.verdient") ? 0 : Array.FindIndex(got[i], v => v > 0) is var f && f < 0 ? int.MaxValue : f).ToArray();
        // Mehr als vier Farben kann niemand auseinanderhalten: Alle weiteren Städte sind grau, die angeklickte wird hell und bekommt ihren Namen
        Color Of(int i) => i < CityColors.Length ? CityColors[i] : _picked == i ? Light : Off;
        string EndName(int i) => i < CityColors.Length || _picked == i ? Sim.Cities[i].Name : "";
        for (int i = 0; i < got.Length; i++) if (since[i] < got[i].Length) _chart.Lines.Add(new(EndName(i), Of(i), got[i], Strength(i), since[i]));
        PowerScale(_chart, got.SelectMany(v => v));
        _caption.Text = T("So viel Strom kommt in jeder Stadt an, Vertrag und Häuser zusammen.");
        _chart.Tip = i =>
        {
            var on = Enumerable.Range(0, got.Length).Where(k => since[k] <= i).ToList();
            return (Ago(_spans[i].From, _spans[i].To), on.Select(k => new Chart.TipLine(Sim.Cities[k].Name, Units.Power(got[k][i], Math.Max(got[k][i], need[k][i])), Of(k), Swatch.Fill)).ToList(), null);
        };

        Heads(T("bekommt"), T("braucht"), T("Ausbau, wächst bis"), T("zahlt"));
        for (int i = 0; i < Sim.Cities.Count; i++)
        {
            var c = Sim.Cities[i];
            var row = AddRow(c.Name + (c.Connected ? "" : T(", noch ohne Kabel")), c.Connected ? Of(i) : new Color(Of(i), 0.5f), Swatch.Fill,
                Units.Power(c.SuppliedKw + (c.Contract?.SuppliedKw ?? 0)), Units.Power(c.DemandKw + (c.Contract?.Kw ?? 0)), Units.Power(c.GoalKw + (c.Contract?.Kw ?? 0)),
                T($"{World.IncomeAt(c.SuppliedKw, c.Plan.DollarsPerMwh) + (c.Contract is { } v ? World.IncomeAt(v.SuppliedKw, v.Price) : 0):N0} $ pro min"));
            row.ShowBar(2, (float)c.Steps / c.MaxSteps);
            row.Faint = !c.Connected;
        }
    }

    /// <summary>Eine Zeile der Tabelle, zugleich Legende. Ein Klick hebt ihre Kurve hervor.</summary>
    sealed partial class Row : PanelContainer
    {
        public const int Height = 42, NameWidth = 400, Side = 16;
        static readonly StyleBoxFlat Plain = Box(new Color(0, 0, 0, 0)), Over = Box(new("2e3740")), Chosen = Box(new("34404b"));
        static StyleBoxFlat Box(Color c) => new() { BgColor = c, BorderColor = new("3f4954"), BorderWidthTop = 2 };

        readonly Label _name = new() { ThemeTypeVariation = UiTheme.Name, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        readonly Control _swatch = new() { CustomMinimumSize = new Vector2(12, 12), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        readonly Label[] _cells = new Label[4];
        ProgressBar? _bar; // entsteht erst, wenn die Zeile einen braucht, sonst hinge er beim Beenden lose herum
        Color _color;
        Swatch _kind;
        bool _over;

        public Row(Action click)
        {
            CustomMinimumSize = new Vector2(0, Height);
            MouseEntered += () => { _over = true; Paint(); };
            MouseExited += () => { _over = false; Paint(); };
            GuiInput += ev => { if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) click(); };
            var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            line.AddThemeConstantOverride("separation", 0);
            AddChild(line);
            var first = new HBoxContainer { CustomMinimumSize = new Vector2(NameWidth, 0), MouseFilter = MouseFilterEnum.Ignore };
            first.AddThemeConstantOverride("separation", 12);
            line.AddChild(first);
            first.AddChild(new Control { CustomMinimumSize = new Vector2(4, 0), MouseFilter = MouseFilterEnum.Ignore });
            _swatch.MouseFilter = MouseFilterEnum.Ignore;
            _swatch.Draw += () => Chart.DrawSwatch(_swatch, Vector2.Zero, _color, _kind);
            first.AddChild(_swatch);
            first.AddChild(_name);
            for (int i = 0; i < _cells.Length; i++) { line.AddChild(_cells[i] = Cell()); _cells[i].ThemeTypeVariation = UiTheme.Name; }
            line.AddChild(new Control { CustomMinimumSize = new Vector2(Side, 0), MouseFilter = MouseFilterEnum.Ignore });
            Paint();
        }

        /// <summary>Alle Spalten gleich breit, Zahlen rechtsbündig.</summary>
        public static Label Cell() => new() { HorizontalAlignment = HorizontalAlignment.Right, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter, CustomMinimumSize = new Vector2(10, 0), ClipText = true };

        bool _picked;
        public bool Picked { set { if (_picked != value) { _picked = value; Paint(); } } }
        public bool Faint { set { var c = value ? Off : UiTheme.Text; _name.AddThemeColorOverride("font_color", c); foreach (var l in _cells) l.AddThemeColorOverride("font_color", c); } }
        void Paint() => AddThemeStyleboxOverride("panel", _picked ? Chosen : _over ? Over : Plain);

        public void Show(string name, Color color, Swatch kind, string[] cells)
        {
            (_name.Text, _color, _kind) = (name, color, kind);
            for (int i = 0; i < _cells.Length; i++) { _cells[i].Visible = i < cells.Length; if (i < cells.Length) _cells[i].Text = cells[i]; }
            if (_bar != null) _bar.Visible = false;
            Faint = false;
            _swatch.QueueRedraw();
        }

        /// <summary>Balken links neben der Zahl.</summary>
        public void ShowBar(int cell, float part)
        {
            if (_bar == null)
            {
                _cells[cell].AddChild(_bar = new() { ShowPercentage = false, MaxValue = 1, CustomMinimumSize = new Vector2(0, 16), MouseFilter = MouseFilterEnum.Ignore });
                _bar.SetAnchorsPreset(LayoutPreset.CenterRight);
                (_bar.OffsetLeft, _bar.OffsetRight, _bar.OffsetTop, _bar.OffsetBottom) = (0, -106, -8, 8);
            }
            _bar.OffsetLeft = -Math.Clamp(_cells[cell].Size.X - 20, 130, 226); // schmales Fenster, kürzerer Balken
            _bar.Visible = true;
            _bar.Value = part;
        }
    }
}
