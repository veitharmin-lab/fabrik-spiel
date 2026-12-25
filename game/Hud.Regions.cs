using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Der Weg aus der Region: Stand der Abschlussaufgabe oben links und am Umspannwerk, danach das Fenster mit den anderen Regionen.
public partial class Hud
{
    RegionsWindow _regions = null!;
    Label _finale = null!, _others = null!;
    DetailPanel.Gauge _finaleBar = null!;
    int _tries;
    float _failed; // so lange steht der letzte Abbruch noch da, in Sekunden
    bool _done;
    /// <summary>Die Landkarte, sobald sie offen ist.</summary>
    Board? Country => Main.Sim.Realm[Sim.Layer.Country];

    void BuildFinale(Control info)
    {
        Readout(info, OpenFinale, _finale = new Label());
        _finale.GetParent().AddChild(_finaleBar = new DetailPanel.Gauge { CustomMinimumSize = new Vector2(280, 20) });
        Readout(info, () => OpenRegions(), _others = new Label()); // der Weg in die anderen Regionen, egal wie weit diese hier ist
        (_tries, _done) = (Main.Sim.FinaleTries, Main.Sim.FinaleDone);
    }

    string SpotName(int spot) => spot < 0 ? T("an der Fernleitung") : T($"in {Main.Sim.Cities[spot].Name}");
    static string Left(long ticks) => ticks > World.TicksPerSecond * 60 ? T($"{(ticks + World.TicksPerSecond * 60 - 1) / (World.TicksPerSecond * 60)} min") : T($"{(ticks + World.TicksPerSecond - 1) / World.TicksPerSecond} s");
    static string LeftOf(World w) => Left(ExportRules.CleanTicks - w.FinaleClean);

    void UpdateFinale(float delta)
    {
        var sim = Main.Sim;
        if (sim.FinaleTries > _tries) _failed = 20;
        _tries = sim.FinaleTries; _failed = Math.Max(0, _failed - delta);
        if (sim.FinaleDone && !_done) _root.AddChild(new DoneText(sim));
        _done = sim.FinaleDone;
        if (_done && sim.Regions.Idle.Count == 0) _regions.Prepare();

        string? first = null, second = null; bool warn = false;
        var stage = sim.Finale;
        int? dark = stage is FinaleStage.Power or FinaleStage.Running ? sim.DarkSpot() : null;
        switch (stage)
        {
            case FinaleStage.Line:
                first = sim.Station == null ? T("Jetzt fehlt noch die Fernleitung hinaus") : T("Die Fernleitung reicht noch nicht hinaus");
                break;
            case FinaleStage.Power or FinaleStage.Running when _failed > 0 && sim.FinaleOutage is { } spot:
                (first, second, warn) = (T($"Stromausfall {SpotName(spot)}"), T("Der Tag beginnt von vorn"), true);
                break;
            case FinaleStage.Power:
                first = T($"Fernleitung: {Units.Filled(sim.ExportKw, sim.FinaleKw, power: true)}");
                if (dark is >= 0 and var city) second = T($"Es fehlt noch Strom {SpotName(city)}");
                break;
            case FinaleStage.Running:
                first = dark is { } now ? T($"Strom fehlt {SpotName(now)}") : T($"Noch {LeftOf(sim)} ohne Ausfall");
                warn = dark != null;
                break;
            case FinaleStage.Done when Country == null:
                (first, second) = (T("Die Region ist versorgt"), T("Weiter ins Land"));
                break;
        }
        Lines(_finale, first, second);
        bool one = sim.Regions.Idle.Count == 1;
        Lines(_others, Country == null ? null : sim.Regions.Idle.Count == 0 ? T("Andere Regionen ansehen")
            : sim.Regions.IncomePerMinute > 0 ? T($"{(one ? T("Die andere Region") : T("Andere Regionen"))}: +{sim.Regions.IncomePerMinute:N0} $ pro Minute") : one ? T("Die andere Region ruht") : T("Andere Regionen ruhen"));
        _others.AddThemeColorOverride("font_color", UiTheme.Muted);
        _finale.AddThemeColorOverride("font_color", warn ? Chart.Warning : UiTheme.Muted);
        _finaleBar.Visible = stage == FinaleStage.Running;
        _finaleBar.Set(sim.FinaleProgress, -1);
    }

    /// <summary>Klick auf die Zeile: dahin, wo es weitergeht.</summary>
    void OpenFinale()
    {
        var sim = Main.Sim;
        if (sim.FinaleDone && Country == null) Onward();
        else if (sim.Station is { } s) ShowDetail(s);
        else ShowInCatalog(EntityKind.GridStation, EntityKind.GridTower);
    }

    /// <summary>Der Schritt ins Land.</summary>
    internal void Onward()
    {
        var sim = Main.Sim;
        if (Country == null) sim.Do(CommandType.RealmOpen, (int)Sim.Layer.Country); // dann fliegt BoardOpening hinaus
        else if (Main.Realm != null) Main.FlyTo(Sim.Layer.Country);
        if (Main.Realm == null) OpenRegions();
    }

    /// <summary>Die Regionen des Lands zum Ansehen und Hinreisen. Ohne Nummer die, in der man gerade ist.</summary>
    internal void OpenRegions(int place = -1)
    {
        if (Country == null) return;
        _upgradesOpen = _catalogOpen = _overview.Visible = _contracts.Visible = _research.Visible = false;
        _regions.Open(place < 0 ? Main.Sim.Regions.Active : place);
    }

    internal void TravelFailed(int place) => _regions.Stuck(place);

    // ---- Umspannwerk und Fernmast ----

    string? LineProblem(Entity e)
    {
        var sim = Main.Sim;
        if (e is GridTower t) return t.From == null ? T("zu weit weg vom nächsten") : null;
        if (!sim.StationWired) return T("kein Kabel");
        if (!sim.LineComplete) return T("die Leitung reicht noch nicht hinaus");
        return sim.ExportKw < sim.ExportWantKw ? T($"es fehlen {Units.Power(sim.ExportWantKw - sim.ExportKw)}") : null;
    }

    TipCard.Content LineTip(Entity e)
    {
        var sim = Main.Sim;
        string flows = sim.LineComplete && sim.ExportWantKw > 0 ? Units.Power(sim.ExportKw, sim.ExportWantKw) : Catalog.Of(e.Kind).Name;
        return new(flows, e == sim.ExitTower ? T("von hier geht sie hinaus") : e is GridStation && sim.Finale == FinaleStage.Running ? T($"noch {LeftOf(sim)} ohne Ausfall") : "", LineProblem(e));
    }

    void StationRows(List<DetailPanel.Row> rows, string icon, string name, string about)
    {
        var sim = Main.Sim;
        void Line() => rows.Add(new(DetailPanel.Kind.Line));
        void Pair(string word, string value) => rows.Add(new(DetailPanel.Kind.Pair, word, value));
        void Text(string text) => rows.Add(new(DetailPanel.Kind.Text, "", text));
        void Bar(double value, double most, bool power = false) => rows.Add(new(DetailPanel.Kind.Bar, "", "", power, value / Math.Max(1, most)));
        void Button(string text, Action press) => rows.Add(new(DetailPanel.Kind.Button, text, Press: press));

        rows.Add(new(DetailPanel.Kind.Head, name, about != "" ? about : sim.FinaleDone ? sim.ExportKw > 0 ? T("versorgt das Land") : T("bereit fürs Land") : T("schickt Strom hinaus"), about != "", Icon: icon));
        Line();
        if (sim.FinaleDone)
        {
            Bar(sim.ExportKw, sim.ExportOfferKw, power: true);
            Pair(T("geht ins Land"), Units.Power(sim.ExportKw));
            Pair(T("möglich wären"), Units.Power(sim.ExportOfferKw));
            Text(T("Möglich ist, was hier auf Dauer übrig bleibt. Verträge und Städte gehen vor."));
            Line();
            if (Country == null) Button(T("Weiter ins Land"), Onward); else Button(T("Regionen"), () => OpenRegions());
            return;
        }
        Bar(sim.ExportKw, sim.FinaleKw, power: true);
        Pair(T("geht hinaus"), Units.Filled(sim.ExportKw, sim.FinaleKw, power: true));
        Pair(T("Fernleitung"), sim.LineComplete ? T("reicht bis zum Rand") : sim.Towers.Count(t => t.From != null) is var n && n == 0 ? T("noch kein Mast") : T($"{n} {(n == 1 ? T("Mast", "Fernleitung") : T("Masten", "Fernleitung"))}, noch nicht am Rand"));
        Pair(T("Städte fertig gebaut"), T($"{sim.Cities.Count(c => c.Built)} von {sim.Cities.Count}"));
        Line();
        rows.Add(new(DetailPanel.Kind.Title, T("Ein Tag und eine Nacht ohne Ausfall")));
        Bar(sim.FinaleClean, ExportRules.CleanTicks);
        Pair(T("geschafft"), T($"{sim.FinaleClean / (World.TicksPerSecond * 60)} von {ExportRules.CleanTicks / (World.TicksPerSecond * 60)} min"));
        if (sim.FinaleOutage is { } spot) Pair(T("zuletzt fehlte Strom"), SpotName(spot));
        Text(T("In allen Städten und an der Fernleitung darf nie länger als 5 Sekunden Strom fehlen."));
    }

    void TowerRows(List<DetailPanel.Row> rows, GridTower t, string icon, string name, string about)
    {
        var sim = Main.Sim;
        void Pair(string word, string value) => rows.Add(new(DetailPanel.Kind.Pair, word, value));
        rows.Add(new(DetailPanel.Kind.Head, name, about != "" ? about : sim.ExportKw > 0 ? T("Strom fließt") : T("kein Strom fließt"), about != "", Icon: icon));
        rows.Add(new(DetailPanel.Kind.Line));
        if (sim.LineComplete) Pair(T("trägt"), Units.Power(sim.ExportKw));
        if (t.From is { } from) Pair(from is GridStation ? T("bis zum Umspannwerk") : T("bis zum Mast davor"), Units.Length(Math.Sqrt(Math.Pow(from.X + from.Size / 2.0 - t.X - t.Size / 2.0, 2) + Math.Pow(from.Y + from.Size / 2.0 - t.Y - t.Size / 2.0, 2))));
        if (sim.ExitTower == t) Pair(T("von hier geht sie hinaus"), "");
        else if (!sim.LineComplete) Pair(T("bis zum Kartenrand"), Units.Length(sim.MapEdge(t.X, t.Y).far / 2.0));
    }

    /// <summary>„Auengau ist versorgt“, ohne Fenster. Es verschwindet von selbst.</summary>
    sealed partial class DoneText : VBoxContainer
    {
        const float Long = 8;
        float _age;

        public DoneText(World w)
        {
            var places = w.Realm.MapOf(Sim.Layer.Country).Places;
            int waiting = w.Realm[Sim.Layer.Country] is { } b ? b.Places.Count(p => !p.Own && !p.Connected && p.Copy == 0) : places.Count - 1;
            MouseFilter = MouseFilterEnum.Ignore;
            SetAnchorsPreset(LayoutPreset.FullRect);
            Alignment = AlignmentMode.End;
            AddThemeConstantOverride("separation", 2);
            void Add(string text, int size, Font font)
            {
                var l = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center };
                l.AddThemeFontOverride("font", font); l.AddThemeFontSizeOverride("font_size", size);
                l.AddThemeColorOverride("font_color", UiTheme.Text); l.AddThemeColorOverride("font_outline_color", new Color("14181d")); l.AddThemeConstantOverride("outline_size", 8);
                AddChild(l);
            }
            Add(T($"{places[w.Regions.Active].Title} ist versorgt"), 44, UiTheme.SemiBold);
            if (waiting > 0) Add(waiting == 1 ? T("Eine Region wartet noch auf Strom") : T($"{waiting} weitere Regionen warten auf Strom"), 24, UiTheme.Medium);
            AddChild(new Control { CustomMinimumSize = new Vector2(0, 170), MouseFilter = MouseFilterEnum.Ignore });
        }

        public override void _Process(double delta)
        {
            _age += (float)delta;
            Modulate = new Color(1, 1, 1, Mathf.Min(Mathf.SmoothStep(0, 0.8f, _age), 1 - Mathf.SmoothStep(Long - 1.5f, Long, _age)));
            if (_age >= Long) QueueFree();
        }
    }
}
