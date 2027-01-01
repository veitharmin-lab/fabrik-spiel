using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Die Übersicht neben einem markierten Bereich: was verschwindet, was es zurückgibt, was verloren geht und was danach ausfällt. Erst „Abreißen“ reißt ab.
public partial class Hud
{
    PanelContainer? _clearBox;
    Label _clearParts = null!, _clearMoney = null!, _clearBack = null!, _clearLost = null!, _clearAfter = null!, _clearHidden = null!;
    Button _clearYes = null!;
    string _clearKey = ""; // wofür die Zeilen geschrieben sind
    Task<ClearingOutlook>? _outlook; string _outlookFor = ""; // die Folgen rechnet ein Helfer nebenher aus
    ClearingOutlook? _after;
    const double Patience = 1.5; // Sekunden, dann gilt, was bis dahin herauskam

    internal bool ClearingShown => _clearBox is { Visible: true };
    /// <summary>Steht fest, was danach ausfällt? Nur für Prüfläufe.</summary>
    internal bool ClearingKnown => ClearingShown && !_clearYes.Disabled;
    internal string ClearingText => string.Join("\n", new[] { _clearMoney, _clearParts, _clearBack, _clearLost, _clearAfter, _clearHidden }.Where(l => l?.Visible == true).Select(l => l.Text));
    internal Rect2 ClearingRect => ClearingShown ? _clearBox!.GetGlobalRect() : default;
    internal Button ClearingYes => _clearYes;

    void BuildClearing()
    {
        _clearBox = new PanelContainer { Visible = false, CustomMinimumSize = new Vector2(380, 0) };
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 4);
        _clearBox.AddChild(box);
        Label Line(string? look = null, Color? color = null)
        {
            var l = new Label { ThemeTypeVariation = look ?? "", AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(340, 0) };
            if (color is { } c) l.AddThemeColorOverride("font_color", c);
            box.AddChild(l); return l;
        }
        _clearMoney = Line(UiTheme.Title); _clearParts = Line(null, UiTheme.Text); _clearBack = Line(); _clearLost = Line(); _clearAfter = Line(null, Chart.Warning); _clearHidden = Line();
        box.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        _clearYes = MakeButton(new Vector2(0, 40)); _clearYes.Text = T("Abreißen"); _clearYes.Pressed += () => Main.ConfirmClearing();
        var no = MakeButton(new Vector2(0, 40)); no.Text = T("Abbrechen"); no.Pressed += () => Main.DropClearing();
        foreach (var b in new[] { _clearYes, no }) { b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; row.AddChild(b); }
        box.AddChild(row);
        _root.AddChild(_clearBox);
        _root.MoveChild(_clearBox, _detail.GetIndex()); // unter Fenstern und Menü
    }

    /// <summary>In jedem Bild: zeigen, was die Auswahl gerade bedeutet, oder nichts.</summary>
    void UpdateClearing()
    {
        bool show = Main.ClearingAsks && !_contracts.Visible && !_research.Visible && !_regions.Visible && !_overview.Visible;
        if (!show) { if (_clearBox != null) _clearBox.Visible = false; if (!Main.ClearingAsks) { _clearKey = _outlookFor = ""; _after = null; } return; }
        if (_clearBox == null) BuildClearing();
        var c = Main.Clearing!;
        Foresee(c);
        string key = $"{c.X} {c.Y} {c.Width} {c.Height} {c.Money} {c.Count} {c.Hidden} {c.Coal} {c.Goods} {c.Stored} {c.Oil} {_after?.GetHashCode()} {_outlook != null}";
        if (key != _clearKey)
        {
            _clearKey = key;
            void Write(Label l, string text) { l.Text = text; l.Visible = text != ""; }
            Write(_clearMoney, ClearingMoney(c));
            Write(_clearParts, ClearingParts(c));
            Write(_clearBack, c.Pieces.Count > 0 && c.Money > 0 ? T($"{PiecesOf(c)} zurück ins Lager") : "");
            Write(_clearLost, LostIn(c) is { Length: > 0 } lost ? c.Goods == 1 && lost.StartsWith("1 ") && !lost.Contains(',') ? T($"{lost} geht verloren") : T($"{lost} gehen verloren") : "");
            bool calm = _after is not { Any: true };
            Write(_clearAfter, _after == null ? T("prüft, was danach ausfällt") : AfterClearing(_after));
            _clearAfter.AddThemeColorOverride("font_color", calm ? UiTheme.Muted : Chart.Warning);
            Write(_clearHidden, c.Hidden > 0 ? T($"{c.Hidden} {(c.Hidden == 1 ? T("Teil ist außer Sicht und bleibt stehen") : T("Teile sind außer Sicht und bleiben stehen"))}") : "");
            _clearYes.Disabled = _after == null;
            _clearBox!.ResetSize();
        }
        _clearBox!.Visible = true;
        _clearBox.Size = _clearBox.GetCombinedMinimumSize();
        _clearBox.Position = BesideClearing(c, _clearBox.Size);
    }

    /// <summary>Rechts neben dem Bereich, sonst links daneben, sonst so weit am Rand, wie es geht.</summary>
    Vector2 BesideClearing(Clearing c, Vector2 size)
    {
        const float gap = 14, edge = 12;
        var at = Main.View.GetGlobalTransformWithCanvas();
        Vector2 from = at * new Vector2(c.X * WorldView.TileW, c.Y * WorldView.TileH) / Scale, to = at * new Vector2((c.X + c.Width) * WorldView.TileW, (c.Y + c.Height) * WorldView.TileH) / Scale;
        var room = _root.Size - size - Vector2.One * edge;
        float x = to.X + gap <= room.X ? to.X + gap : from.X - gap - size.X >= edge ? from.X - gap - size.X : room.X;
        float floor = _toolBar.Visible ? Mathf.Min(room.Y, _toolBar.GetGlobalRect().Position.Y - size.Y - 8) : room.Y;
        return new Vector2(Mathf.Round(x), Mathf.Round(Mathf.Clamp(from.Y, edge, Mathf.Max(edge, floor))));
    }

    /// <summary>Lässt ausrechnen, was danach ausfällt, und noch einmal, wenn sich die Auswahl ändert.</summary>
    void Foresee(Clearing c)
    {
        if (_outlook is { IsCompleted: true } done)
        {
            if (done.IsCompletedSuccessfully) _after = done.Result;
            else { GD.PushError($"Folgen des Abrisses: {done.Exception}"); _after = new(); } // dann eben ohne
            _outlook = null;
        }
        string now = $"{c.X} {c.Y} {c.Width} {c.Height} {c.Parts.Count}";
        if (_outlook != null || _outlookFor == now) return;
        if (!_outlookFor.StartsWith($"{c.X} {c.Y} {c.Width} {c.Height} ")) _after = null; // ein anderer Bereich, die alte Antwort gilt nicht
        _outlookFor = now;
        string save = SaveGame.Write(Main.Sim); var (a, b) = Main.ClearingArea!.Value; var clock = Stopwatch.StartNew();
        _outlook = Task.Run(() => ClearingOutlook.Of(save, a.X, a.Y, b.X, b.Y, () => clock.Elapsed.TotalSeconds > Patience));
    }

    // ---- Texte ----

    static string ClearingMoney(Clearing c) => c.Money > 0 || c.Pieces.Count == 0 ? T($"+{c.Money:N0} $") : T($"{PiecesOf(c)} zurück ins Lager");

    /// <summary>An der Maus, solange man noch zieht: nur das Nötigste.</summary>
    string ClearingTip(Clearing c) => Main.ClearingAsks || c.Count == 0 ? "" : $"{c.Count} {(c.Count == 1 ? T("Teil") : T("Teile"))}\n{ClearingMoney(c)}";

    /// <summary>Was ein Klick auf etwas Geplantes oder Vorgemerktes täte.</summary>
    static string CancelTip(World sim, Order o)
    {
        bool many = o.Site > 0 && sim.Orders.Any(q => q != o && q.Site == o.Site);
        if (o.Type == OrderType.Remove) return many ? T("ganzen Abriss zurücknehmen") : T("Abriss zurücknehmen");
        return many ? T("ganzen Bauplan zurücknehmen") : o.Site > 0 ? T("Planung zurücknehmen") : o.Type == OrderType.Build ? T($"+{sim.RefundOf(o.Kind):N0} $") : "";
    }

    static string PiecesOf(Clearing c) => string.Join(", ", c.Pieces.Select(p => $"{p.Value} {Catalog.Piece(p.Key, p.Value)}"));

    static string LostIn(Clearing c)
    {
        var all = new List<string>();
        if (c.Coal > 0) all.Add(T($"{Units.Mass(c.Coal)} Kohle"));
        if (c.Oil >= 1000) all.Add(T($"{Units.Mass(c.Oil / 1000.0)} Öl"));
        if (c.Goods > 0) all.Add($"{c.Goods} {(c.Goods == 1 ? T("Teil in Arbeit") : T("Teile in Arbeit"))}");
        if (c.Stored / KwhTicks >= 1) all.Add(T($"{Units.Energy(c.Stored / KwhTicks)} aus Speichern"));
        return string.Join(", ", all);
    }

    string AfterClearing(ClearingOutlook o)
    {
        if (!o.Any) return T("Sonst fällt nichts aus.");
        const int most = 3; var cities = Main.Sim.Cities; var lines = new List<string>();
        foreach (var d in o.Deals.Take(most)) lines.Add(T($"Vertrag {cities[d.City].Name} platzt: {d.Fine:N0} $ Strafe pro Minute"));
        foreach (var l in o.Cities.Take(most)) lines.Add(T($"{cities[l.City].Name}: es fehlen {Units.Power(l.LackKw)}"));
        int more = Math.Max(0, o.Deals.Count - most) + Math.Max(0, o.Cities.Count - most);
        if (more > 0) lines.Add(more == 1 ? T("und ein weiterer Ausfall") : T($"und {more} weitere Ausfälle"));
        if (o.Idle > 0) lines.Add(o.Idle == 1 ? T("Eine Maschine daneben steht ohne Strom") : T($"{o.Idle} Maschinen daneben stehen ohne Strom"));
        return string.Join("\n", lines);
    }

    /// <summary>„3 Kraftwerke, 6 Minen, 24 Bänder“: große Gebäude zuerst, gleiche Arten zusammen.</summary>
    static string ClearingParts(Clearing c)
    {
        var sums = new Dictionary<(string One, string Many), int>(); var order = new List<(string, string)>();
        foreach (var (k, n) in c.Kinds.OrderByDescending(p => World.SizeOf(p.Key)).ThenBy(p => p.Key))
        {
            var words = GroupOf(k);
            if (!sums.ContainsKey(words)) order.Add(words);
            sums[words] = sums.GetValueOrDefault(words) + n;
        }
        return string.Join(", ", order.Select(w => $"{sums[w]} {Low(sums[w] == 1 ? w.Item1 : w.Item2)}"));
    }

    static (string One, string Many) GroupOf(EntityKind k) => k switch
    {
        EntityKind.Plant or EntityKind.Plant2 or EntityKind.OilPlant or EntityKind.MotorHall => (T("Kraftwerk"), T("Kraftwerke")),
        EntityKind.Turbine or EntityKind.Turbine2 => (T("Windrad"), T("Windräder")),
        EntityKind.Miner => (T("Mine"), T("Minen")),
        EntityKind.Mill => (T("Mühle"), T("Mühlen")),
        EntityKind.Lab => (T("Labor"), T("Labore")),
        EntityKind.Freight => (T("Bahnhof"), T("Bahnhöfe")),
        EntityKind.Battery => (T("Batterie"), T("Batterien")),
        EntityKind.Module => (T("Solarmodul"), T("Solarmodule")),
        EntityKind.CrystalModule => (T("Kristallmodul"), T("Kristallmodule")),
        EntityKind.Inverter => (T("Wechselrichter"), T("Wechselrichter", "viele")),
        EntityKind.SandStore => (T("Sandspeicher"), T("Sandspeicher", "viele")),
        EntityKind.Mirror => (T("Spiegel"), T("Spiegel", "viele")),
        EntityKind.SunTower => (T("Sonnenturm"), T("Sonnentürme")),
        EntityKind.Pump => (T("Tiefpumpe"), T("Tiefpumpen")),
        EntityKind.Tank => (T("Tank"), T("Tanks")),
        EntityKind.Column => (T("Raffinerie"), T("Raffinerien")),
        EntityKind.Coker => (T("Koker"), T("Koker", "viele")),
        EntityKind.Injector => (T("Einpresssonde"), T("Einpresssonden")),
        EntityKind.Belt => (T("Band"), T("Bänder")),
        EntityKind.Splitter => (T("Splitter"), T("Splitter", "viele")),
        EntityKind.Crossing => (T("Brücke"), T("Brücken")),
        EntityKind.Cable => (T("Kabel"), T("Kabel", "viele")),
        EntityKind.Pipe => (T("Rohr"), T("Rohre")),
        EntityKind.Pole or EntityKind.GridTower => (T("Mast"), T("Masten")),
        _ when WorksSpec.Of(k) != null => (T("Fabrik"), T("Fabriken")),
        _ => (Catalog.Of(k).Name, Catalog.Of(k).Name),
    };
}
