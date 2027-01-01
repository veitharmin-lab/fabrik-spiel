using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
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
    Foresight? _outlook; string _outlookFor = ""; ulong _outlookDue; // die Folgen rechnet ein Helfer nebenher aus
    ClearingOutlook? _after; bool _afterAll; // was bisher feststeht, und ob das schon alles ist
    const double Patience = 1.5, Longest = 12; // Sekunden: dann darf man antworten, und dann hört er auf
    const ulong Settle = 400; // Millisekunden ohne Änderung, bevor er neu anfängt

    /// <summary>Eine Rechnung zu genau einer Auswahl. Ändert sich die, wird sie vergessen.</summary>
    sealed class Foresight
    {
        internal readonly CancellationTokenSource Stop = new(); internal readonly Stopwatch Clock = Stopwatch.StartNew();
        internal volatile ClearingOutlook? SoFar; internal Task<ClearingOutlook> Work = null!;
    }

    internal bool ClearingShown => _clearBox is { Visible: true };
    /// <summary>Darf man antworten, und steht fest, was danach ausfällt? Nur für Prüfläufe.</summary>
    internal bool ClearingReady => ClearingShown && !_clearYes.Disabled;
    internal bool ClearingKnown => ClearingReady && _afterAll;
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
        _root.MoveChild(_clearBox, _tip.GetIndex()); // über der Detailansicht, unter Fenstern und Menü
    }

    /// <summary>In jedem Bild: zeigen, was die Auswahl gerade bedeutet, oder nichts.</summary>
    void UpdateClearing()
    {
        bool show = Main.ClearingAsks && !WindowOpen && !_catalogOpen && !_upgradesOpen;
        if (!show) { if (_clearBox != null) _clearBox.Visible = false; Forget(); return; }
        if (_clearBox == null) BuildClearing();
        var c = Main.Clearing!;
        Foresee(c);
        string wait = c.Parts.Count > 0 && Main.View.WaitsForMe(new(c.X, c.Y, c.Width, c.Height)) is { Length: > 0 } far ? char.ToUpper(far[0]) + far[1..] : ""; // mit Kameras reicht die Sicht weiter, als man gerade arbeiten kann
        string key = $"{wait} {c.X} {c.Y} {c.Width} {c.Height} {c.Money} {c.Count} {c.Hidden} {c.Coal} {c.Goods} {c.Stored} {string.Join(',', c.Fluids.Values)} {_after?.GetHashCode()} {_afterAll}";
        if (key != _clearKey)
        {
            _clearKey = key;
            void Write(Label l, string text) { l.Text = text; l.Visible = text != ""; }
            Write(_clearMoney, ClearingMoney(c));
            Write(_clearParts, ClearingParts(c));
            Write(_clearBack, c.Pieces.Count > 0 && c.Money > 0 ? T($"{PiecesOf(c)} zurück ins Lager") : "");
            Write(_clearLost, LostIn(c) is { Length: > 0 } lost ? lost.StartsWith("1 ") && !lost.Contains(',') ? T($"{lost} geht verloren") : T($"{lost} gehen verloren") : "");
            bool calm = _after is not { Any: true };
            Write(_clearAfter, AfterClearing(_after));
            _clearAfter.AddThemeColorOverride("font_color", calm ? UiTheme.Muted : Chart.Warning);
            string hidden = c.Hidden > 0 ? T($"{c.Hidden} {(c.Hidden == 1 ? T("Teil ist außer Sicht und bleibt stehen") : T("Teile sind außer Sicht und bleiben stehen"))}") : "";
            Write(_clearHidden, $"{hidden}\n{wait}".Trim('\n'));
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
        x = Mathf.Round(Mathf.Clamp(x, edge, Mathf.Max(edge, room.X)));
        // Oben nie unter die Leiste links oder die Knöpfe rechts, je nachdem, was über ihr liegt
        float top = new[] { _infoPanel, _corner }.Where(b => b.IsVisibleInTree() && b.GetRect() is var r && r.Position.X < x + size.X + 6 && r.End.X > x - 6).Select(b => b.GetRect().End.Y + 8).Append(edge).Max();
        return new Vector2(x, Mathf.Round(Mathf.Clamp(from.Y, Mathf.Min(top, Mathf.Max(edge, floor)), Mathf.Max(edge, floor))));
    }

    /// <summary>Lässt ausrechnen, was danach ausfällt, und noch einmal, wenn sich die Auswahl ändert.</summary>
    void Foresee(Clearing c)
    {
        string now = $"{c.X} {c.Y} {c.Width} {c.Height} {c.Parts.Count} {c.Plans.Count} {c.Hidden} {c.Marked}";
        if (now != _outlookFor)
        {
            bool first = _outlookFor == "";
            Forget();
            (_outlookFor, _outlookDue) = (now, Time.GetTicksMsec() + (first ? 0 : Settle)); // wer daran entlangläuft, ändert die Auswahl dauernd
        }
        if (_outlook == null && !_afterAll && Time.GetTicksMsec() >= _outlookDue)
        {
            string save = SaveGame.Write(Main.Sim); var (a, b) = Main.ClearingArea!.Value; var run = _outlook = new();
            run.Work = Task.Run(() => ClearingOutlook.Of(save, a.X, a.Y, b.X, b.Y, () => run.Stop.IsCancellationRequested || run.Clock.Elapsed.TotalSeconds > Longest, o => run.SoFar = o));
        }
        if (_outlook is not { } at) return;
        if (!at.Work.IsCompleted) { if (at.Clock.Elapsed.TotalSeconds > Patience && at.SoFar != null) _after = at.SoFar; return; }
        if (at.Work.IsCompletedSuccessfully) _after = at.Work.Result;
        else { GD.PushError($"Folgen des Abrisses: {at.Work.Exception}"); _after = new(); } // Reached = 0: nicht bekannt
        (_afterAll, _outlook) = (true, null);
    }

    /// <summary>Was für eine andere Auswahl gerechnet wurde, gilt nicht mehr.</summary>
    void Forget()
    {
        _outlook?.Stop.Cancel();
        (_outlook, _after, _afterAll, _outlookFor, _clearKey) = (null, null, false, "", "");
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
        foreach (var (f, grams) in c.Fluids) if (grams >= 1000) all.Add($"{Units.Mass(grams / 1000.0)} {Low(Catalog.Of(f).Name)}");
        if (c.Goods > 0) all.Add($"{c.Goods} {(c.Goods == 1 ? T("Teil in Arbeit") : T("Teile in Arbeit"))}");
        if (c.Stored / KwhTicks >= 1) all.Add(T($"{Units.Energy(c.Stored / KwhTicks)} aus Speichern"));
        return string.Join(", ", all);
    }

    /// <summary>Gesagt wird nur, was gerechnet ist: wem Strom fehlt, und bis wann das gilt.</summary>
    string AfterClearing(ClearingOutlook? o)
    {
        if (o is not { Any: true })
            return !_afterAll ? T("prüft, wem danach Strom fehlt") : o!.Reached == 0 ? T("Was danach ausfällt, ließ sich nicht prüfen.")
                : T($"In den nächsten {(o.Reached >= 120 ? T($"{o.Reached / 60} Minuten") : T($"{o.Reached} Sekunden"))} fehlt sonst nirgends Strom.");
        const int most = 3, soon = 60; var cities = Main.Sim.Cities; var lines = new List<string>();
        string When(int from) => from < soon ? "" : T($", aber erst in {BoardText.Time(from / 60 * 60)}");
        foreach (var d in o.Deals.Take(most)) lines.Add(T($"Vertrag {cities[d.City].Name} fällt aus: {d.Fine:N0} $ Strafe pro Minute") + When(d.From));
        foreach (var l in o.Cities.Take(most)) lines.Add(T($"{cities[l.City].Name}: es fehlen {Units.Power(l.LackKw)}") + When(l.From));
        int more = Math.Max(0, o.Deals.Count - most) + Math.Max(0, o.Cities.Count - most);
        if (more > 0) lines.Add(more == 1 ? T("und ein weiterer Ausfall") : T($"und {more} weitere Ausfälle"));
        if (o.LineCut) lines.Add(T("Die Fernleitung ist unterbrochen"));
        else if (o.ExportKw > 0) lines.Add(T($"Fernleitung: {Units.Power(o.ExportKw)} weniger"));
        if (o.FinaleLost) lines.Add(T("Der Tag ohne Ausfall beginnt von vorn"));
        if (o.Idle > 0) lines.Add(o.Idle == 1 ? T("Eine Maschine daneben steht still") : T($"{o.Idle} Maschinen daneben stehen still"));
        if (o.Slow > 0) lines.Add(o.Slow == 1 ? T("Eine Maschine wird langsamer") : T($"{o.Slow} Maschinen werden langsamer"));
        return string.Join("\n", lines);
    }

    /// <summary>„3 Kraftwerke, 6 Minen, 24 Bänder“: große Gebäude zuerst, gleiche Arten zusammen. Zahl und Wort bleiben in einer Zeile.</summary>
    static string ClearingParts(Clearing c)
    {
        var sums = new Dictionary<(string One, string Many), int>(); var order = new List<(string, string)>();
        foreach (var (k, n) in c.Kinds.OrderByDescending(p => World.SizeOf(p.Key)).ThenBy(p => p.Key))
        {
            var words = GroupOf(k);
            if (!sums.ContainsKey(words)) order.Add(words);
            sums[words] = sums.GetValueOrDefault(words) + n;
        }
        return string.Join(", ", order.Select(w => $"{sums[w]}\u00a0{Low(sums[w] == 1 ? w.Item1 : w.Item2)}"));
    }

    static (string One, string Many) GroupOf(EntityKind k) => k switch
    {
        EntityKind.Plant or EntityKind.Plant2 or EntityKind.Plant3 or EntityKind.OilPlant or EntityKind.MotorHall => (T("Kraftwerk"), T("Kraftwerke")),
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
        EntityKind.WellPump or EntityKind.ShorePump => (T("Wasserpumpe"), T("Wasserpumpen")),
        EntityKind.Booster => (T("Druckstation"), T("Druckstationen")),
        EntityKind.Purifier => (T("Wasseraufbereitung"), T("Wasseraufbereitungen")),
        EntityKind.Column => (T("Raffinerie"), T("Raffinerien")),
        EntityKind.Coker => (T("Koker"), T("Koker", "viele")),
        EntityKind.Injector => (T("Einpresssonde"), T("Einpresssonden")),
        EntityKind.Belt => (T("Band"), T("Bänder")),
        EntityKind.Splitter => (T("Splitter"), T("Splitter", "viele")),
        EntityKind.Crossing => (T("Brücke"), T("Brücken")),
        EntityKind.Cable => (T("Kabel"), T("Kabel", "viele")),
        EntityKind.Pipe => (T("Rohr"), T("Rohre")),
        EntityKind.Pole => (T("Mast"), T("Masten")),
        _ when WorksSpec.Of(k) != null => (T("Fabrik"), T("Fabriken")),
        _ => (Catalog.Of(k).Name, Catalog.Of(k).Name),
    };
}
