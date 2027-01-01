using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Draufzeigen: höchstens zwei Zeilen und eine in Orange, wenn etwas fehlt. Anklicken: alle Werte in einem Fenster rechts.
// Aufbau nach ui/draufzeigen/draufzeigen.md.
public partial class Hud
{
    TipCard _tip = null!;
    DetailPanel _detail = null!;
    /// <summary>Was angeklickt ist, null = nichts.</summary>
    internal Entity? Detail { get; private set; }

    public void ShowDetail(Entity? e)
    {
        Detail = e is Belt or Crossing ? null : e; // ein Band zeigt seinen ganzen Abschnitt, siehe ShowRoute
        DetailRoute = null;
        if (Detail != null) _upgradesOpen = _catalogOpen = false;
    }

    void UpdateDetail()
    {
        var sim = Main.Sim;
        if (Detail is { } gone && !(gone is City c ? sim.Cities.Contains(c) : gone == (gone is Cable ? sim.CableAt(gone.X, gone.Y) : gone is Pipe ? sim.PipeAt(gone.X, gone.Y) : sim.At(gone.X, gone.Y)))) Detail = null;
        if (_upgradesOpen || _catalogOpen) Detail = null;
        FindRoute();
        // Unter einem großen Fenster ruht es, sonst läge es darüber und finge dessen Klicks ab. Danach ist es wieder da
        _detail.Visible = Detail != null && !BigOpen;
        if (!_detail.Visible || Detail is not { } e) return;
        float top = _corner.GetRect().End.Y + 6, screen = _root.Size.Y - top - 6, free = _toolBar.GetRect().Position.Y - top - 6;
        if (_fitted != (e, screen)) (_fitted, _overBar, _detail.Tight) = ((e, screen), false, 0);
        // Passt es nicht, wird es enger gesetzt und bleibt dann so. Erst wenn auch das nicht reicht, darf es über die Bauleiste ragen
        for (var rows = RowsFor(e); ; _detail.Tight++)
        {
            _detail.Show(rows, Lexicon.For(e));
            _detail.Size = _detail.GetCombinedMinimumSize();
            if (_detail.Size.Y <= (_overBar ? screen : free)) break;
            if (_detail.Tight < 2) continue;
            if (_overBar) break;
            (_overBar, _detail.Tight) = (true, -1);
        }
        _detail.Scale = Vector2.One * Math.Clamp(screen / _detail.Size.Y, 0.65f, 1);
        _detail.Position = new Vector2(_root.Size.X - _detail.Size.X * _detail.Scale.X - 12, top);
    }
    (Entity? Of, float Room) _fitted;
    bool _overBar;

    // ---- Kurz ----

    static string? Problem(PlantLimit limit) => limit switch
    {
        PlantLimit.NoCable => T("kein Kabel"),
        PlantLimit.NoCity => T("keine Stadt am Kabel"),
        PlantLimit.NoCoal => T("keine Kohle"),
        PlantLimit.NoWater => T("kein Wasser"),
        PlantLimit.LittleWater => T("zu wenig Wasser"),
        PlantLimit.LittleCoal => T("zu wenig Kohle"),
        PlantLimit.CableFull => T("Kabel voll"),
        _ => null,
    };

    /// <summary>Was wirklich klemmt. Ist nur gerade kein Strom übrig, steht das ruhig bei NextLevel.</summary>
    internal static string? Problem(City c, World w) => c.Limit switch
    {
        _ when c.Connected && !c.Lit => Units.Power(c.DemandKw - c.SuppliedKw) is var lacks && c.ShortAtEvening ? T($"abends fehlen {lacks}") : T($"es fehlen {lacks}"),
        CityLimit.NoCable => T("noch kein Kabel"),
        CityLimit.NoCoal => T("braucht Kohle per Band"),
        CityLimit.Soot => w.Burners.Count > 0 ? T("Kraftwerk zu nah") : T("Kohlekraftwerk zu nah"),
        _ => null,
    };

    /// <summary>„Level 3 ab 50 MW“: Der Bedarf am Tag zählt, damit die Schwelle nicht mit der Uhrzeit wandert. Will sie Reserve, steht sie dabei.</summary>
    static string NextLevel(City c, bool brief = false)
    {
        int next = c.Level + 1, kw = c.NextLevelKw, spare = Units.RoundUp(c.NextLevelNeedsKw) - Units.RoundUp(kw); // so gerundet, dass beides zusammen aufgeht
        return spare > 0 && !brief ? T($"Level {next} ab {Units.AtLeast(kw)} und {Units.AtLeast(spare)} Reserve")
            : c.LoadPercent == 100 ? T($"Level {next} ab {Units.AtLeast(kw)}") : T($"Level {next} ab {Units.AtLeast(kw)} tagsüber");
    }

    /// <summary>Wann sie dort ist, oder was dafür noch fehlt.</summary>
    static string UntilLevel(City c, World w) => c.Limit == CityLimit.NoWind ? LastingLack(w) : c.Limit == CityLimit.NoNight ? T("nachts reicht es nicht")
        : c.TicksToLevel() is { } ticks ? T($"in {Left(ticks)}") : c.LacksForLevelKw is var kw && kw == 0 ? T("gerade ist nichts frei")
        : c.CableShort ? T("Kabel schafft nicht so viel") : T($"{Units.AtLeast(kw)} mehr nötig"); // „fehlen“ heißt, dass es jetzt schon dunkel ist

    string? PowerProblem(Entity e, int percent) => Main.Sim.NeedKw(e) == 0 ? null
        : e.Feeder == null ? T("kein Mast in der Nähe") : percent == 0 ? T("kein Strom") : percent < 100 ? T("zu wenig Strom") : null;
    string OwnPower(Entity e, int percent) => Main.Sim.NeedKw(e) is > 0 and var need ? Units.Power(need * percent / 100, need) : "";

    /// <summary>„kein Stahl“, wenn gar nichts mehr geht, sonst „zu wenig Stahl“.</summary>
    static string? PartsProblem(Works m) => m.Power < m.Spec.LeastPower && m.Done > 0 ? T("zu wenig Strom, der Kristall reißt") : m.Lacks == ItemType.None ? null : m.BusyPercent == 0 ? Catalog.Of(m.Lacks).None : T($"zu wenig {Catalog.Of(m.Lacks).Name}");

    string? Problem(Entity e) => e switch
    {
        Miner m => PowerProblem(m, m.Power),
        Splitter s => Enumerable.Range(0, Splitter.Ways).Any(i => Main.Sim.LeadsOut(s, i)) ? null : T("kein Band am Ausgang"),
        Works m => PowerProblem(m, m.Power) ?? PartsProblem(m),
        Inverter { Fields.Count: 0 } => T("kein Solarmodul daneben"),
        Source { IsHub: true } s when !Main.View.Connected(s) => T("kein Kabel"),
        Source { IsHub: true, HasUse: false } => T("keine Stadt am Kabel"),
        SunModule or Mirror or SunTower => SunProblem(e),
        Plant p => Problem(p.LimitNow),
        WaterPump or Booster => WaterProblem(e),
        IPiped => OilProblem(e),
        FreightYard f => FreightProblem(f),
        Mill m => PowerProblem(m, m.Power) ?? (m.Input == 0 ? T("keine Kohle") : null),
        Lab l => l.Feeder == null ? T("kein Mast in der Nähe") : Main.Sim.LabMode == LabMode.First ? PowerProblem(l, l.Power) : null, // auf übrigen Strom warten ist kein Fehler
        GridStation or GridTower => LineProblem(e),
        Cable c when Main.View.IsFull(c) => T("Kabel voll"),
        Pole { Live: false } => T("kein Strom"),
        City c => Problem(c, Main.Sim),
        _ => null,
    };

    internal TipCard.Content TipFor(Entity? e)
    {
        var sim = Main.Sim;
        if (e == null || e == Detail || DetailRoute != null && DetailRoute.Pieces.Any(p => p.On == e)) return default;
        TipCard.Content Two(string first, string second = "") => new(first, second, Problem(e));
        return e switch
        {
            Belt b => Two(Units.Rate(sim.RateOf(b), sim.BeltMaxRate)),
            Splitter s => Two(Units.Rate(sim.RateOf(s.In), sim.BeltMaxRate)),
            Crossing x => Two(T($"oben {Units.Rate(sim.RateOf(x.Over), sim.BeltMaxRate)}"), T($"unten {Units.Rate(sim.RateOf(x.Under), sim.BeltMaxRate)}")),
            Miner m => Two(Catalog.Flow(m.Ore, sim.RateOf(m), sim.MinerRate(m.Cells)), OwnPower(m, m.Power)),
            Works { Spec.HasChute: true } m => Two(Catalog.Flow(m.Recipe.Out, sim.RateOf(m), World.MaxRateOf(m.Recipe)), OwnPower(m, m.Power)),
            Works m => Two(m.Full ? T("Hof ist voll") : m.Part > 0 ? T($"{Catalog.Of(m.Recipe.Builds!.Value).Name} zu {m.Part * 100:0} % fertig") : Catalog.Of(m.Kind).Name, m.YardCount > 0 ? T($"{m.YardCount} fertig auf dem Hof") : OwnPower(m, m.Power)),
            FreightYard f => FreightTip(f),
            Turbine t => Two(Units.Power(t.LoadKw, t.MaxKw), T($"Wind {sim.WindPercent} %") + (t.YieldPercent < 100 ? T(", steht zu eng") : "")),
            Battery b => Two(Stored(b), BatteryDoes(b)),
            SunModule or Inverter or SandStore or Mirror or SunTower => SunTip(e) is var (first, second) ? Two(first, second) : default,
            Plant p => Two(Units.Power(p.LoadKw, sim.MaxKwOf(p.Kind))),
            WaterPump or Booster => WaterTip(e) is var (wet, own) ? Two(wet, own) : default,
            IPiped or Pipe or OilTank => OilTip(e) is var (one, more) ? Two(one, more) : default,
            Mill m => Two(T($"{Units.Rate(sim.RateOf(m), sim.MillRate)} Kohlenstaub"), OwnPower(m, m.Power)),
            Lab l => l.Power > 0 ? Two(T($"{Catalog.Points(sim, l.Power)} Punkte pro Minute"), OwnPower(l, l.Power)) : Two(LabRests(l)),
            Pole p => Two(p.NetNeedKw == 0 ? p.Live ? T("unter Strom") : T("Strommast") : Units.Power(p.NetSuppliedKw, p.NetNeedKw)),
            GridStation or GridTower => LineTip(e),
            Cable c => Two(Units.Power(c.LoadKw, sim.CableMaxKw), c.Line.LossKw > 0 ? T($"{c.Line.LossPercent:0.#} % Verlust") : ""),
            City c => new(c.Name, "", Problem(c, sim), LevelOf(c), c.Built && c.Lit ? null : c,
                [(c.LoadPercent > 100 ? T("braucht abends") : c.LoadPercent < 100 ? T("braucht nachts") : T("braucht"), Units.Power(c.DemandKw)), c.Built && c.Lit ? ("", T($"+{World.IncomeAt(c.GoalKw, c.Plan.DollarsPerMwh):N0} $ pro Minute")) : (FullyBuilt(c), Units.Power(c.PeakKw))],
                c.Built || Problem(c, sim) != null ? null : (NextLevel(c), UntilLevel(c, sim))),
            _ => default,
        };
    }

    static string Stored(Store b) => Units.Energy(b.Stored / KwhTicks, b.Capacity / KwhTicks);
    static string AllStored(IReadOnlyList<Store> all) => Units.Energy(all.Sum(b => b.Stored) / KwhTicks, all.Sum(b => b.Capacity) / KwhTicks);
    const double KwhTicks = 3600.0 * World.TicksPerSecond;
    internal string BatteryDoes(Battery b) => b.LoadKw > 0 ? T($"liefert {Units.Power(b.LoadKw)}") : b.ChargeKw > 0 ? T($"lädt mit {Units.Power(b.ChargeKw)}") : b.Level > 0.96 ? T("voll") : b is { Keeps: true, AvailableKw: > 0 } ? T("hebt den Rest für Verträge auf") : b.Level < 0.01 ? T($"leer, wartet auf {(b.Late || Main.Sim.Turbines.Count == 0 ? T("Sonne") : T("Wind"))}") : Main.Sim.Inverters.Count == 0 ? T("wartet auf übrigen Wind") : Main.Sim.Turbines.Count == 0 ? T("wartet auf übrige Sonne") : T("wartet auf übrigen Wind oder Sonne");

    /// <summary>Was einer dunklen Stadt fehlt, und ob es an den Verträgen liegt.</summary>
    internal static string Lacks(int kw, bool evening, bool kept) => (evening ? T($"Abends braucht sie mehr als tagsüber, es fehlen {Units.Power(kw)}.") : T($"Es fehlen {Units.Power(kw)}.")) + (kept ? " " + T("Die Speicher heben ihren Rest für Verträge auf.") : "");

    /// <summary>Warum ein Labor ohne Strom dasteht.</summary>
    string LabRests(Lab l) => !Main.Sim.ResearchLeft ? T("alles erforscht") : Main.Sim.LabMode == LabMode.Off ? T("ausgeschaltet") : l.Feeder == null || Main.Sim.LabMode == LabMode.First ? T("Labor") : T("wartet auf übrigen Strom");

    /// <summary>Das letzte Level steht mit dem Bedarf am Tag da. Braucht sie abends mehr, muss das hier dabeistehen.</summary>
    static string FullyBuilt(City c) => c.Built ? T("höchstens") : c.PeakKw > c.GoalKw ? T("voll ausgebaut, abends") : T("voll ausgebaut");
    static string LevelOf(City c) => T($"Level {c.Level} von {c.MaxLevel}");

    // ---- Ausführlich ----

    List<DetailPanel.Row> RowsFor(Entity e)
    {
        if (e is FreightYard yard) return FreightRows(yard);
        var sim = Main.Sim;
        var rows = new List<DetailPanel.Row>();
        if (e is Belt or Crossing) { RouteRows(rows); return rows; }
        void Head(string icon, string name, string sub, bool warn = false) => rows.Add(new(DetailPanel.Kind.Head, name, sub, warn, Icon: icon));
        void Line() => rows.Add(new(DetailPanel.Kind.Line));
        void Pair(string word, string value) => rows.Add(new(DetailPanel.Kind.Pair, word, value));
        void Title(string text, bool warn = false) => rows.Add(new(DetailPanel.Kind.Title, text, "", warn));
        void Text(string text) => rows.Add(new(DetailPanel.Kind.Text, "", text));
        void Bar(double value, double most, double mark = -1, bool power = false) => rows.Add(new(DetailPanel.Kind.Bar, "", "", power, value / Math.Max(1e-9, most), mark < 0 ? -1 : mark / Math.Max(1e-9, most)));
        void Button(string text, Action press, bool? on = null) => rows.Add(new(DetailPanel.Kind.Button, text, Press: press, At: on == null ? 0 : on.Value ? 2 : 1));
        void OwnUse(Entity m, int percent)
        {
            if (sim.NeedKw(m) is not (> 0 and var need)) return;
            Line();
            Pair(T("bekommt Strom"), Units.Filled(need * percent / 100, need, power: true));
        }

        string about = Problem(e) ?? "";
        string icon = e is City ? "symbol_haus_hell" : Catalog.Of(e.Kind).Icon, name = e is City town ? town.Name : Catalog.Of(e.Kind).Name;
        switch (e)
        {
            case City c:
                Head(icon, name, c.Type.Wish); Line();
                rows.Add(new(DetailPanel.Kind.Town, LevelOf(c), c.Built ? T("fertig gebaut") : NextLevel(c, brief: true), Town: LevelBar.Reading.Of(c)));
                Pair(T("bekommt"), Units.Filled(c.SuppliedKw, c.DemandKw, power: true));
                if (!c.Built && !c.Held) Pair(T("noch frei für sie"), c.SpareKw > 0 && c.Lit ? Units.Power(Math.Min(c.SpareKw, c.PeakKw - c.DayKw)) : T("nichts"));
                if (c.NeededReserveKw > 0 && !c.Built) Pair(T("will als Reserve"), Units.Power(c.NeededReserveKw));
                if (c.LoadPercent != 100) Pair(T("tagsüber braucht sie"), Units.Power(c.DayKw)); // daran hängt das Level
                if (c.EveningKw > c.DemandKw && !c.Built) Pair(T("abends braucht sie"), Units.Power(c.EveningKw));
                Pair(FullyBuilt(c), Units.Power(c.PeakKw));
                if (c.WantsCoal)
                {
                    Pair(T("Kohle"), T($"{Units.Rate(c.CoalRate(sim.Tick))} von {Units.Rate(c.CoalNeed)}"));
                    Pair(T("Kohle höchstens"), Units.Rate(c.CoalNeedAtPeak));
                }
                Growth(c);
                Line();
                Pair(T("zahlt"), T($"{c.Plan.DollarsPerMwh} $/MWh"));
                Pair(T("bringt dir gerade"), T($"{World.IncomeAt(c.SuppliedKw, c.Plan.DollarsPerMwh):N0} $ pro Minute"));
                if (c.Contract is { } deal) { Pair(T("Vertrag"), Units.Filled(deal.SuppliedKw, deal.Kw, power: true)); Button(T("Vertrag"), () => OpenContract(c)); }
                Button(T("Verlauf"), () => OpenOverview(Overview.Page.Cities));
                break;
            case Plant p:
                Head(icon, name, about != "" ? about : p.LimitNow switch { PlantLimit.Starting => T("fährt hoch"), PlantLimit.Remainder => T("Rest reicht für kein Stockwerk"), PlantLimit.CityFull => p.SurplusKw >= PowerRules.HouseKw ? T("Übriges geht billig ins Netz") : T("Stadt braucht nicht mehr"), _ => T("läuft voll") }, about != "");
                Line();
                Bar(p.LoadKw, sim.MaxKwOf(p.Kind), power: true);
                Pair(T("liefert"), Units.Filled(p.LoadKw, sim.MaxKwOf(p.Kind), power: true));
                Pair(T("Ausbau"), T($"Stufe {sim.StageOf(p.Kind)} von {UpgradeRules.Stages}"));
                if (p.FactoryKw > 0) { Pair(T("an die Städte"), Units.Power(p.LoadKw - p.FactoryKw)); Pair(T("an die eigene Fabrik"), Units.Power(p.FactoryKw)); }
                if (p.SurplusKw >= PowerRules.HouseKw) { Pair(T("übrig, ins Netz"), Units.Power(p.SurplusKw)); Pair(T("bringt"), T($"{World.IncomeAt(p.SurplusKw, PowerRules.SurplusPrice):N0} $ pro Minute")); }
                // Übriges lohnt sich in einer Stadt mehr: die nächste ohne Kabel nennen
                if (p.SurplusKw >= PowerRules.HouseKw && sim.Cities.Where(c => !c.Connected).MinBy(c => Away(p, c)) is { } next) Pair(T("nächste Stadt"), $"{next.Name}, {Units.Length(Away(p, next))}");
                Line();
                Pair(p.Fuel == ItemType.Dust ? T("verbrennt Kohlenstaub") : T("verbrennt Kohle"), $"{Units.Rate(sim.RateOf(p), sim.MaxRateOf(p.Kind, p.Fuel))}");
                Line();
                Title(T("Bunker"));
                Pair(T("Kohle"), p.Coal == 0 ? T("leer") : Units.Filled(p.Coal, p.Spec.Capacity)); Bar(p.Coal, p.Spec.Capacity);
                if (p.Spec.DustPercent > 0) { Pair(T("Kohlenstaub"), p.Dust == 0 ? T("leer") : Units.Filled(p.Dust, p.Spec.Capacity)); Bar(p.Dust, p.Spec.Capacity); }
                if (p.NeedsWater) Line();
                PlantWater(p, text => Title(text), (word, value) => Pair(word, value), (value, most) => Bar(value, most), Text);
                Button(T("Verlauf"), () => OpenOverview(Overview.Page.Power));
                break;
            case Splitter s:
                Head(icon, name, about != "" ? about : T("verteilt der Reihe nach"), about != ""); Line();
                Bar(sim.RateOf(s.In), sim.BeltMaxRate);
                Pair(T("kommt an"), Units.Rate(sim.RateOf(s.In), sim.BeltMaxRate));
                Line();
                foreach (int i in Enumerable.Range(0, Splitter.Ways).OrderBy(i => ((int)s.WayOf(i) + 1) % 4)) // im Uhrzeigersinn ab oben, damit die Zeilen beim Drehen stehen bleiben
                    Pair(s.WayOf(i) switch { Dir.East => T("nach rechts"), Dir.South => T("nach unten"), Dir.West => T("nach links"), _ => T("nach oben") }, sim.LeadsOut(s, i) ? Units.Rate(sim.RateOf(s.Out(i))) : T("nichts angeschlossen"));
                break;
            case Miner m:
                Head(icon, name, about != "" ? about : m.Working ? T("fördert") : T("wartet, das Band ist voll"), about != ""); Line();
                Bar(sim.RateOf(m), sim.MinerRate(m.Cells));
                Pair(T($"fördert {Catalog.Of(m.Ore).Name}"), Units.Rate(sim.RateOf(m), sim.MinerRate(m.Cells)));
                Pair(T($"{Catalog.Of(m.Ore).Name} unter der Mine"), T($"{m.Cells * 25} %"));
                OwnUse(m, m.Power);
                Button(T("Verlauf"), () => OpenOverview(Overview.Page.Resources));
                break;
            case Mill m:
                Head(icon, name, about != "" ? about : m.Working ? T("mahlt") : T("wartet, das Band ist voll"), about != ""); Line();
                Bar(sim.RateOf(m), sim.MillRate);
                Pair(T("mahlt Kohlenstaub"), Units.Rate(sim.RateOf(m), sim.MillRate));
                Pair(T("Kohle im Trog"), m.Input == 0 ? T("leer") : Units.Filled(m.Input, MillRules.Capacity));
                OwnUse(m, m.Power);
                Button(T("Verlauf"), () => OpenOverview(Overview.Page.Resources));
                break;
            case Works m:
                bool big = !m.Spec.HasChute;
                Head(icon, name, about != "" ? about : m.Full ? big ? T("wartet, der Hof ist voll") : T("wartet, das Band ist voll") : m.Working || m.BusyPercent > 0 ? big ? T($"baut {Catalog.Words(m.Recipe.Builds!.Value).one} {Catalog.Piece(m.Recipe.Builds!.Value)}") : T("arbeitet") : T("wartet auf Teile"), about != ""); Line();
                if (big)
                {
                    Bar(m.Part, 1);
                    Pair($"{Catalog.Words(m.Recipe.Builds!.Value).next} {Catalog.Piece(m.Recipe.Builds!.Value)}", T($"{m.Part * 100:0} %"));
                    for (int i = m.Spec.Recipes.Length - 1; i >= 0; i--) if (i == m.Spec.Recipes.Length - 1 || m.Yard[i] > 0) Pair(m.Spec.Recipes.Length > 1 ? T($"{Catalog.Piece(m.Spec.Recipes[i].Builds!.Value, 2)} auf dem Hof") : T("auf dem Hof"), $"{m.Yard[i]}");
                    Pair(T("der Hof fasst"), $"{m.Spec.Yard}");
                }
                else
                {
                    Bar(sim.RateOf(m), World.MaxRateOf(m.Recipe));
                    var made = Catalog.Of(m.Recipe.Out);
                    Pair(T($"macht {made.Name}"), made.Pieces ? T($"{Units.PerMinute(sim.RateOf(m), World.MaxRateOf(m.Recipe))}/min") : Units.Rate(sim.RateOf(m), World.MaxRateOf(m.Recipe)));
                }
                Line();
                Title(T("Im Lager"));
                foreach (var part in m.Spec.Inputs)
                    if (part is not (ItemType.Generator or ItemType.Blade) || m.StockOf(part) > 0 || sim.StateOf(EntityKind.GeneratorWorks) == BuildState.Free)
                    if (part != ItemType.Crystal || m.StockOf(part) > 0 || sim.StateOf(EntityKind.CrystalPuller) == BuildState.Free)
                        Pair(Catalog.Of(part).Name, m.StockOf(part) == 0 ? T("leer") : Catalog.Of(part).Pieces ? T($"{m.StockOf(part)} von {m.Spec.RoomFor(part)}") : Units.Filled(m.StockOf(part), m.Spec.RoomFor(part)));
                OwnUse(m, m.Power);
                if (m.Spec.LeastPower > 0) { if (m.Lost > 0) Pair(T("gerissene Kristalle"), $"{m.Lost}"); Text(T($"Ein Kristall wächst an einem Stück. Fällt der Strom unter {m.Spec.LeastPower} %, reißt er, und das Silizium ist weg.")); }
                if (big) { Line(); Text(T($"Fertiges holst du dir über den Katalog: {Catalog.Of(m.Recipe.Builds!.Value).Name} wählen und hinstellen.")); }
                Button(T("Verlauf"), () => OpenOverview(Overview.Page.Resources));
                break;
            case Turbine t:
                Head(icon, name, about != "" ? about : WindRules.IsCalm(sim.WindPercent) ? T("Flaute") : t.LoadKw > 0 ? T("läuft") : T("niemand braucht gerade Strom"), about != ""); Line();
                Bar(t.LoadKw, t.MaxKw, t.AvailableKw, power: true);
                Pair(T("liefert"), Units.Filled(t.LoadKw, t.MaxKw, power: true));
                Pair(T("möglich bei diesem Wind"), Units.Power(t.AvailableKw));
                Pair(T("im Schnitt möglich"), Units.Power(t.MaxKw * WindRules.MeanPercent / 100));
                if (t.FactoryKw > 0) Pair(T("an die eigene Fabrik"), Units.Power(t.FactoryKw));
                if (t.SurplusKw >= PowerRules.HouseKw) Pair(T("übrig, ins Netz"), Units.Power(t.SurplusKw));
                Line();
                Pair(T("Wind"), T($"{sim.WindPercent} %"));
                if (t.YieldPercent < 100) { Pair(T("davon kommt hier an"), T($"{t.YieldPercent} %")); Text(T($"Das nächste Windrad steht zu nah. Den vollen Wind gibt es ab {Units.Length(t.Kind == EntityKind.Turbine2 ? WindRules.BigSpacing : WindRules.Spacing)} Abstand.")); }
                Button(T("Verlauf"), () => OpenOverview(Overview.Page.Power));
                break;
            case Battery b:
                Head(icon, name, about != "" ? about : BatteryDoes(b), about != ""); Line();
                Bar(b.Level, 1, power: true);
                Pair(T("Vorrat"), Stored(b));
                if (b.Keep > 0) Pair(T("davon für Verträge"), Units.Energy(Math.Min(b.Stored, b.Keep) / KwhTicks));
                if (b.ChargeKw > 0) Pair(T("lädt mit"), Units.Filled(b.ChargeKw, BatteryRules.Kw, power: true)); else Pair(T("liefert"), Units.Filled(b.LoadKw, BatteryRules.Kw, power: true));
                Pair(T("kommt wieder heraus"), T($"{BatteryRules.EfficiencyPercent} %"));
                if (sim.Batteries.Count > 1) Pair(T($"alle {sim.Batteries.Count} Batterien"), AllStored(sim.Batteries));
                Text(b.Late ? T("Sie lädt nur mit Strom aus Wind und Sonne, den gerade niemand braucht. Weil hier auch die Sonne liefert, hilft sie erst, wenn die Kohle nicht mehr reicht.") : b.Keep > 0 ? T("Sie lädt nur mit Strom aus Wind, den gerade niemand braucht.") : T("Sie lädt nur mit Strom aus Wind, den gerade niemand braucht, und hilft, bevor Kohle verbrannt wird."));
                if (b.Keep > 0) Text(KeepsFor(b));
                Button(T("Verlauf"), () => OpenOverview(Overview.Page.Power));
                break;
            case SunModule or Inverter or SandStore or Mirror or SunTower:
                SunRows(e, rows, icon, name, about);
                Button(T("Verlauf"), () => OpenOverview(Overview.Page.Power));
                break;
            case WaterPump or Booster:
                WaterRows(e, rows, icon, name, about);
                break;
            case IPiped or Pipe or OilTank:
                OilRows(e, rows, icon, name, about);
                Button(T("Verlauf"), () => OpenOverview(e is Burner ? Overview.Page.Power : Overview.Page.Resources));
                break;
            case Lab l:
                Head(icon, name, about != "" ? about : l.Power > 0 ? T("forscht") : LabRests(l), about != ""); Line();
                Bar(l.Power, 100, power: true);
                Pair(T("bekommt Strom"), Units.Filled(ResearchRules.LabKw * l.Power / 100, ResearchRules.LabKw, power: true));
                Pair(T("forscht"), T($"{Catalog.Points(sim, l.Power)} Punkte pro Minute"));
                if (sim.Labs.Count > 1) Pair(T($"alle {sim.Labs.Count} Labore"), Units.Filled(sim.LabKw, sim.Labs.Count * ResearchRules.LabKw, power: true));
                Line();
                Title(T("Strom für alle Labore"));
                foreach (var (mode, word) in new[] { (LabMode.Rest, T("Übriger")), (LabMode.First, T("Vorrang")), (LabMode.Off, T("Aus")) })
                    Button(word, () => sim.Do(CommandType.SetLabs, (int)mode), sim.LabMode == mode);
                Text(sim.LabMode switch { LabMode.Rest => T("Sie nehmen nur, was die Städte nicht brauchen."), LabMode.First => T("Nur Verträge gehen noch vor. Den Städten kann Strom fehlen."), _ => T("Alle Labore stehen still.") });
                Line();
                Button(T("Forschung"), ToggleResearch);
                Button(T("Verlauf"), () => OpenOverview(Overview.Page.Power));
                break;
            case Cable c:
                Head(icon, name, about != "" ? about : c.LoadKw > 0 ? T("Strom fließt") : T("kein Strom fließt"), about != ""); Line();
                Bar(c.LoadKw, sim.CableMaxKw, power: true);
                Pair(T("trägt"), Units.Filled(c.LoadKw, sim.CableMaxKw, power: true));
                Pair(T("Länge der Leitung"), Units.Length(c.Line.Cells));
                if (c.Line.LossKw > 0) Pair(T("Verlust"), T($"{Units.Power(c.Line.LossKw)}, {c.Line.LossPercent:0.#} %"));
                Button(T("Verlauf"), () => OpenOverview(Overview.Page.Power));
                break;
            case Pole p:
                Head(icon, name, about != "" ? about : T("unter Strom"), about != ""); Line();
                if (p.NetNeedKw > 0) { Bar(p.NetSuppliedKw, p.NetNeedKw, power: true); Pair(T("alle verbundenen Masten"), Units.Filled(p.NetSuppliedKw, p.NetNeedKw, power: true)); }
                var around = sim.InPoleReach(p.X, p.Y).ToList();
                Pair(T("Minen im Umkreis"), $"{around.Count(o => o is Miner)}");
                if (around.Exists(o => o is Mill)) Pair(T("Mühlen im Umkreis"), $"{around.Count(o => o is Mill)}");
                if (around.Exists(o => o is Works)) Pair(T("Fabriken im Umkreis"), $"{around.Count(o => o is Works)}");
                if (around.Exists(o => o is Lab)) Pair(T("Labore im Umkreis"), $"{around.Count(o => o is Lab)}");
                if (around.Exists(o => o is Turbine)) Pair(T("Windräder im Umkreis"), $"{around.Count(o => o is Turbine)}");
                if (around.Exists(o => o is Battery)) Pair(T("Batterien im Umkreis"), $"{around.Count(o => o is Battery)}");
                if (around.Exists(o => o is Inverter)) Pair(T("Wechselrichter im Umkreis"), $"{around.Count(o => o is Inverter)}");
                if (around.Exists(o => o is SandStore)) Pair(T("Sandspeicher im Umkreis"), $"{around.Count(o => o is SandStore)}");
                if (around.Exists(o => o is SunTower)) Pair(T("Sonnentürme im Umkreis"), $"{around.Count(o => o is SunTower)}");
                if (around.Exists(o => o is Pump)) Pair(T("Tiefpumpen im Umkreis"), $"{around.Count(o => o is Pump)}");
                if (around.Exists(o => o is Refiner or Injector)) Pair(T("Ölanlagen im Umkreis"), $"{around.Count(o => o is Refiner or Injector)}");
                if (around.Exists(o => o is WaterPump)) Pair(T("Wasserpumpen im Umkreis"), $"{around.Count(o => o is WaterPump)}");
                if (around.Exists(o => o is Booster)) Pair(T("Druckstationen im Umkreis"), $"{around.Count(o => o is Booster)}");
                Pair(T("Kraftwerke im Umkreis"), $"{around.Count(o => o is Plant or Burner)}");
                Button(T("Verlauf"), () => OpenOverview(Overview.Page.Power));
                break;
            case GridStation: StationRows(rows, icon, name, about); break;
            case GridTower t: TowerRows(rows, t, icon, name, about); break;
        }
        return rows;

        static int Away(Plant p, City c) => Math.Max(0, Math.Max(c.X - p.X, p.X - c.X - c.Layout.Width)) + Math.Max(0, Math.Max(c.Y - p.Y, p.Y - c.Y - c.Layout.Height)); // so viel Kabel braucht es etwa

        // Wie es weitergeht: orange nur, wenn etwas klemmt. Ist der Strom nur verteilt, steht da ruhig, wie viel zum nächsten Level fehlt
        void Growth(City c)
        {
            if (c.Built && c.Lit) return;
            Line();
            string? stopped = c.Limit switch
            {
                _ when c.Connected && !c.Lit => (c.CableShort ? T("Mehr Strom passt nicht durch die Kabel zu ihr. ") : "") + Lacks(c.DemandKw - c.SuppliedKw, c.ShortAtEvening, sim.WaitsForDeals(c)),
                CityLimit.NoCable => T("Es kommt noch kein Kabel an."),
                CityLimit.NoCoal => T("Es fehlt Kohle, sie kommt per Band."),
                CityLimit.Soot => T($"Ein {(sim.Burners.Count > 0 ? T("Kraftwerk mit Schornstein") : T("Kohlekraftwerk"))} steht näher als {Units.Length(c.SmokeRadius)}."),
                _ => null,
            };
            if (stopped != null) { Title(c.Built ? T("Zu wenig Strom") : T("Der Bau ruht"), warn: true); Text(stopped); return; }
            int next = c.Level + 1, lacks = c.LacksForLevelKw;
            string missing = lacks == 0 ? "" : c.Type.ReservePercent > 0 ? T($"Für Level {next} sind {Units.AtLeast(lacks)} mehr nötig, die Reserve mitgezählt.") : T($"Für Level {next} sind {Units.AtLeast(lacks)} mehr nötig.");
            switch (c.Limit)
            {
                case CityLimit.NoWind: Title(T("Wächst nicht weiter")); Text(sim.Burners.Count == 0 ? T("Über Flauten hinweg reicht der Wind nicht für mehr.") : sim.Turbines.Count == 0 ? T("Es kommt nicht genug Öl nach, um noch mehr zu versorgen.") : T("Auf Dauer reicht der Strom nicht für mehr, weder aus Wind noch aus Öl.")); return;
                case CityLimit.NoNight: Title(T("Wächst nicht weiter")); Text(T("Durch die Nacht reicht der Strom nicht für mehr. Es fehlen Speicher, oder die Sonne füllt sie am Tag nicht.")); return;
                case CityLimit.NoSpare when lacks == 0 && c.LoadPercent > 100: Title(T("Wächst nach dem Abend weiter")); Text(T("Abends ist für sie kein Strom mehr frei, tagsüber schon.")); return;
                case CityLimit.NoSpare when lacks == 0: Title(T("Wächst gerade nicht")); Text(T("Gerade ist für sie kein Strom mehr frei, auf Dauer schon.")); return;
                case CityLimit.NoReserve when c.SpareKw >= c.NeededReserveKw: Title(T("Wächst gerade nicht")); Text(T($"Sie will {Units.Power(c.NeededReserveKw)} Reserve. Gerade ist weniger frei, auf Dauer reicht es.")); return;
                case CityLimit.NoReserve: Title(T("Wächst nicht weiter")); Text(T($"Sie will {Units.Power(c.NeededReserveKw)} Reserve, frei sind {Units.Power(c.SpareKw)}. {missing}")); return;
                case not CityLimit.None: Title(T("Wächst nicht weiter")); Text((c.CableShort ? T("Mehr Strom passt nicht durch die Kabel zu ihr. ") : T("Sie wächst nur, solange Strom für sie frei ist. ")) + missing); return;
            }
            bool lasts = c.GrowsToKw > c.DayKw; // sonst baut sie mit Strom, für den auf Dauer die Kohle fehlt
            Title(c.TicksToLevel() is { } ticks ? T($"Wächst, Level {next} in {Left(ticks)}") : !lasts ? T("Wächst") : c.LoadPercent == 100 ? T($"Wächst noch bis {Units.Power(c.GrowsToKw)}") : T($"Wächst noch bis {Units.Power(c.GrowsToKw)} tagsüber"));
            int more = Math.Max(1, c.ActiveSites) * c.ReservePerSite - c.ReserveKw;
            Text(lacks > 0 ? (!lasts ? T("Auf Dauer ist für sie kein Strom mehr frei. ") : c.CableShort ? T("Mehr passt nicht durch die Kabel zu ihr. ") : "") + missing : c.ActiveSites < CityRules.MaxSites && c.HasFreeLot && more > 0 ? T($"Mit {Units.Power(more)} mehr freiem Strom wächst sie schneller.") : T("Sie wächst, solange Strom für sie frei ist."));
        }
    }

    void OpenContract(City c)
    {
        if (!_contracts.Visible) ToggleContracts();
        _contracts.Pick(c);
    }
}

/// <summary>Kurze Karte an der Maus.</summary>
public partial class TipCard : PanelContainer
{
    /// <param name="Right">steht rechts neben der ersten Zeile</param>
    /// <param name="Growing">Balken der Stadt, solange sie wächst</param>
    /// <param name="Pairs">Wort und Wert, zwei nebeneinander</param>
    /// <param name="Next">links, was als Nächstes kommt, rechts, wann oder was dafür fehlt</param>
    public readonly record struct Content(string First, string Rest = "", string? Problem = null, string Right = "", City? Growing = null, (string word, string value)[]? Pairs = null, (string word, string value)? Next = null)
    {
        public bool Empty => string.IsNullOrEmpty(First);
    }

    readonly Label _first = Line(UiTheme.Name), _right = Line(UiTheme.Name), _rest = new(), _problem = Line(UiTheme.Name);
    readonly Label[] _pairs = { new(), Line(UiTheme.Name), new(), Line(UiTheme.Name) };
    readonly Label _next = new(), _until = Line(UiTheme.Name);
    readonly HBoxContainer _row = new(), _goal = new();
    readonly LevelBar _bar = new() { CustomMinimumSize = new Vector2(288, 43), Numbers = true };

    static Label Line(string look) => new() { ThemeTypeVariation = look };

    public TipCard()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = UiTheme.Surface, BorderColor = new("5d6a75"), BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2, ContentMarginLeft = 12, ContentMarginRight = 12, ContentMarginTop = 6, ContentMarginBottom = 8 });
        var box = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        box.AddThemeConstantOverride("separation", 0);
        AddChild(box);
        var head = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        _first.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _right.AddThemeFontSizeOverride("font_size", 18);
        _right.AddThemeFontOverride("font", UiTheme.Medium);
        head.AddThemeConstantOverride("separation", 24);
        head.AddChild(_first); head.AddChild(_right);
        _row.MouseFilter = MouseFilterEnum.Ignore;
        _row.AddThemeConstantOverride("separation", 6);
        for (int i = 0; i < 4; i++) { _pairs[i].AddThemeFontSizeOverride("font_size", 18); _row.AddChild(_pairs[i]); if (i == 1) _row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(18, 0), MouseFilter = MouseFilterEnum.Ignore }); }
        _goal.MouseFilter = MouseFilterEnum.Ignore;
        _goal.AddThemeConstantOverride("separation", 24);
        _next.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        foreach (var l in new[] { _next, _until }) { l.AddThemeFontSizeOverride("font_size", 18); _goal.AddChild(l); }
        _problem.AddThemeColorOverride("font_color", Chart.Warning);
        foreach (var c in new Control[] { head, _bar, _row, _goal, _rest, _problem }) box.AddChild(c);
    }

    public void Show(in Content c)
    {
        Visible = !c.Empty;
        if (c.Empty) return;
        void Set(Label l, string? text) { l.Text = Up(text ?? ""); l.Visible = l.Text != ""; }
        Set(_first, c.First); Set(_right, c.Right); Set(_rest, c.Rest); Set(_problem, c.Problem);
        _bar.Visible = c.Growing != null;
        if (c.Growing is { } city) _bar.Set(city);
        _row.Visible = c.Pairs != null;
        if (c.Pairs is { Length: 2 } p) (_pairs[0].Text, _pairs[1].Text, _pairs[2].Text, _pairs[3].Text) = (Up(p[0].word), p[0].value, Up(p[1].word), p[1].value);
        _goal.Visible = c.Next != null;
        if (c.Next is var (word, value)) (_next.Text, _until.Text) = (Up(word), value);
    }
}

/// <summary>Fenster rechts mit allen Werten. Es bekommt nur eine Liste von Zeilen und baut sich nur um, wenn andere Zeilen kommen, damit Knöpfe beim Drücken nicht verschwinden.</summary>
public partial class DetailPanel : PanelContainer
{
    /// <summary>Town: Level und Strom einer Stadt oder eines Orts in einem Balken. Note: heller Satz über mehrere Zeilen. Offer: Überschrift, rechts steht, was noch fehlt. Price: Knopf mit Preis rechts, ohne Press ist er aus, Icon ist hier sein fester Name.</summary>
    public enum Kind { Head, Line, Pair, Good, Title, Text, Bar, Town, Button, Note, Offer, Price }
    public readonly record struct Row(Kind Kind, string Name = "", string Value = "", bool Warn = false, double At = 0, double Most = -1, string Icon = "", Action? Press = null, Texture2D? Picture = null, LevelBar.Reading Town = default);

    public required Action Closed;
    /// <summary>Schlägt den Artikel im Lexikon auf. Ohne Angabe gibt es keinen Buchknopf.</summary>
    public Action<Lexicon.Link>? Read;
    Lexicon.Link? _article;
    Button? _book;
    internal Rect2 BookRect => IsVisibleInTree() && _book is { Visible: true } b ? b.GetGlobalRect() : default; // nur für Prüfläufe
    readonly VBoxContainer _box = new() { CustomMinimumSize = new Vector2(392, 0) };
    readonly List<Action<Row>> _updates = new();
    string _shape = "";
    /// <summary>Enger setzen, wenn der Platz nicht reicht: 0 = normal, 1 = eng, 2 = so eng es geht.</summary>
    public int Tight;
    /// <summary>Ein Knopf ist gerade gedrückt. Dann besser nichts umbauen, sonst geht der Klick verloren.</summary>
    public bool Held { get; private set; }
    void Watch(Button b) { b.ButtonDown += () => Held = true; b.ButtonUp += () => Held = false; }

    public override void _Ready()
    {
        var margin = new MarginContainer();
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", 6);
        AddChild(margin);
        margin.AddChild(_box);
        _box.AddThemeConstantOverride("separation", 5);
    }

    /// <param name="article">der Artikel dazu, auf der Landkarte gibt es noch keine</param>
    public void Show(List<Row> rows, Lexicon.Link? article = null)
    {
        _article = article;
        if (Languages.Current != Fabrik.Sim.Language.German) rows = rows.ConvertAll(r => r with { Name = Up(r.Name), Value = r.Kind is Kind.Pair or Kind.Good or Kind.Offer or Kind.Price ? r.Value : Up(r.Value) });
        string shape = Tight + string.Join('|', rows.Select(r => $"{r.Kind}{(r.Kind is Kind.Pair or Kind.Good or Kind.Button ? r.Name : r.Icon)}"));
        if (shape != _shape)
        {
            _shape = shape; _updates.Clear(); Held = false;
            _box.AddThemeConstantOverride("separation", 5 - 2 * Tight);
            foreach (var old in _box.GetChildren()) { _box.RemoveChild(old); old.QueueFree(); }
            HBoxContainer? buttons = null;
            foreach (var r in rows) _updates.Add(Make(r, ref buttons));
        }
        for (int i = 0; i < rows.Count; i++) _updates[i](rows[i]);
    }

    Action<Row> Make(Row r, ref HBoxContainer? buttons)
    {
        switch (r.Kind)
        {
            case Kind.Line: buttons = null; _box.AddChild(new HSeparator()); return _ => { };
            case Kind.Head:
            {
                var head = new HBoxContainer();
                head.AddThemeConstantOverride("separation", 12);
                var picture = new TextureRect { Texture = r.Picture ?? UiTheme.Picture(r.Icon), CustomMinimumSize = r.Picture != null && Tight == 0 ? new Vector2(80, 84) : new Vector2(72, 72 - 8 * Tight), StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize };
                head.AddChild(picture);
                var words = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
                words.AddThemeConstantOverride("separation", 0);
                var name = new Label { ThemeTypeVariation = UiTheme.Title };
                var sub = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
                words.AddChild(name); words.AddChild(sub);
                head.AddChild(words);
                // Schließen und Buch übereinander, daneben bliebe für lange Namen zu wenig Platz
                var side = new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
                side.AddThemeConstantOverride("separation", 4);
                head.AddChild(side);
                var book = _book = LexiconWindow.BookButton(() => { if (_article is { } a) Read?.Invoke(a); });
                var close = Hud.MakeButton(new Vector2(44, 40));
                close.Icon = UiTheme.Picture("zeichen_schliessen");
                close.IconAlignment = HorizontalAlignment.Center;
                close.Pressed += () => Closed();
                side.AddChild(close);
                side.AddChild(book);
                if (_article != null) foreach (var b in new[] { close, book }) (b.ThemeTypeVariation, b.CustomMinimumSize) = (UiTheme.LowButton, new Vector2(44, 36 - 3 * Tight));
                _box.AddChild(head);
                sub.Size = new Vector2(_box.CustomMinimumSize.X - picture.CustomMinimumSize.X - close.GetCombinedMinimumSize().X - 2 * 12, 0); // die Breite gleich mitgeben, dann stimmt die Höhe sofort
                return n => { book.Visible = Read != null && _article != null; name.Text = n.Name; sub.Text = n.Value; sub.AddThemeColorOverride("font_color", n.Warn ? Chart.Warning : UiTheme.Muted); if (n.Picture != null) picture.Texture = n.Picture; };
            }
            case Kind.Pair:
            {
                var (row, right) = Pair(new Label { Text = r.Name }, new Label { ThemeTypeVariation = UiTheme.Name });
                _box.AddChild(row);
                return n => right.Text = n.Value;
            }
            case Kind.Good:
            {
                var (row, right) = Pair(new Label { Text = r.Name }, new Label { ThemeTypeVariation = UiTheme.Name });
                row.AddThemeConstantOverride("separation", 10);
                var picture = new TextureRect { Texture = r.Picture, CustomMinimumSize = new Vector2(32, 28), TextureFilter = TextureFilterEnum.Nearest, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
                row.AddChild(picture); row.MoveChild(picture, 0);
                _box.AddChild(row);
                return n => right.Text = n.Value;
            }
            case Kind.Town:
            {
                var left = new Label { ThemeTypeVariation = UiTheme.Name };
                var (row, right) = Pair(left, new Label());
                _box.AddChild(row);
                var bar = new LevelBar { CustomMinimumSize = new Vector2(0, 47), Numbers = true };
                _box.AddChild(bar);
                return n => { left.Text = n.Name; right.Text = n.Value; bar.Set(n.Town); };
            }
            case Kind.Title:
            {
                var l = new Label { ThemeTypeVariation = UiTheme.Name };
                _box.AddChild(l);
                return n => { l.Text = n.Name; l.AddThemeColorOverride("font_color", n.Warn ? Chart.Warning : UiTheme.Text); };
            }
            case Kind.Text:
            {
                var l = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Size = new Vector2(_box.CustomMinimumSize.X, 0) };
                _box.AddChild(l);
                return n => l.Text = n.Value;
            }
            case Kind.Note:
            {
                var l = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Size = new Vector2(_box.CustomMinimumSize.X, 0) };
                l.AddThemeFontOverride("font", UiTheme.SemiBold);
                _box.AddChild(l);
                return n => { l.Text = n.Value; l.AddThemeColorOverride("font_color", n.Warn ? Chart.Warning : UiTheme.Text); };
            }
            case Kind.Offer:
            {
                var left = new Label { ThemeTypeVariation = UiTheme.Name };
                var (row, right) = Pair(left, new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, HorizontalAlignment = HorizontalAlignment.Right, ClipText = true }); // lange Gründe machen das Fenster nicht breiter
                left.SizeFlagsHorizontal = SizeFlags.Fill;
                row.AddThemeConstantOverride("separation", 12);
                _box.AddChild(row);
                return n => { left.Text = n.Name; right.Text = n.Value; };
            }
            case Kind.Price:
            {
                buttons = null;
                var b = Hud.MakeButton(new Vector2(0, 52 - 6 * Tight));
                (b.Name, b.Alignment) = (r.Icon, HorizontalAlignment.Left);
                var price = new Label { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore, OffsetRight = -14, OffsetBottom = -4 };
                price.AddThemeFontOverride("font", UiTheme.SemiBold);
                price.SetAnchorsPreset(LayoutPreset.FullRect, true);
                b.AddChild(price);
                Action? press = null;
                b.Pressed += () => press?.Invoke();
                Watch(b);
                _box.AddChild(b);
                return n => { press = n.Press; b.Text = n.Name; price.Text = n.Value; b.Disabled = press == null; price.AddThemeColorOverride("font_color", press == null ? new Color("949b9b") : UiTheme.Text); };
            }
            case Kind.Bar:
            {
                var bar = new Gauge { CustomMinimumSize = new Vector2(0, r.Warn ? 28 : 20), Power = r.Warn };
                _box.AddChild(bar);
                return n => bar.Set(n.At, n.Most);
            }
            default:
            {
                if (buttons == null)
                {
                    if (r.At == 0) _box.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });
                    _box.AddChild(buttons = new HBoxContainer());
                    buttons.AddThemeConstantOverride("separation", 10);
                }
                var b = Hud.MakeButton(new Vector2(0, 52));
                b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                b.Text = r.Name;
                if (r.At > 0) (b.ToggleMode, b.ThemeTypeVariation) = (true, UiTheme.ToolButton); // einer von mehreren, der gewählte ist hell umrandet
                Action? press = null;
                b.Pressed += () => press?.Invoke();
                Watch(b);
                buttons.AddChild(b);
                return n => { press = n.Press; if (n.At > 0) b.SetPressedNoSignal(n.At > 1); };
            }
        }
    }

    static (HBoxContainer, Label) Pair(Label left, Label right)
    {
        var row = new HBoxContainer();
        left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(left); row.AddChild(right);
        return (row, right);
    }

    /// <summary>Balken: Kupfer für Strom, sonst Stahl. Der helle Strich zeigt, was gebraucht wird.</summary>
    public sealed partial class Gauge : Control
    {
        public bool Power;
        double _value = -1, _mark;
        public Gauge() => MouseFilter = MouseFilterEnum.Ignore;
        public void Set(double value, double mark) { if ((value, mark) == (_value, _mark)) return; (_value, _mark) = (value, mark); QueueRedraw(); }
        public override void _Draw()
        {
            var r = new Rect2(0, 3, Size.X, Size.Y - 6);
            DrawRect(r, new Color("14181d"));
            DrawRect(new Rect2(0, r.End.Y - 2, Size.X, 2), new Color("414c56"));
            float w = Size.X - 8;
            DrawRect(new Rect2(4, r.Position.Y + 4, w * (float)Math.Clamp(_value, 0, 1), r.Size.Y - 9), Power ? new Color("c47c50") : new Color("9aa9b2"));
            if (_mark >= 0) DrawRect(new Rect2(4 + w * (float)Math.Clamp(_mark, 0, 1) - 2, 0, 4, Size.Y), UiTheme.Text);
        }
    }
}
