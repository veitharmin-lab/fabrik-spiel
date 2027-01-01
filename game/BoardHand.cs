using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Was man in der Hand hat: Karte einfärben, Vorschau, Text an der Maus, bauen und abreißen. Aufbau nach ui/ebenen, Punkt 3. Leitungen: BoardHandLine.cs.</summary>
public partial class BoardHand : BoardPart
{
    readonly BoardNote _note = new();
    object? _target; (int, Vector2) _aimed = (-1, default); // worauf das Abrisswerkzeug zeigt
    readonly BoardSure _sure = new(); // ob das Werk unter der Maus wirklich weg soll

    /// <summary>Wofür die Karte gerade eingefärbt ist. Der letzte Wert zählt, wie weit die Vorkommen leer sind, denn auch das ändert, wo etwas passt.</summary>
    (StationKind kind, int changes, int fields)? _painted;
    /// <summary>Wofür Text und Vorschau zuletzt gerechnet wurden.</summary>
    object? _asked;
    Layer? _layer;
    int _done = -1; // hier wurde gerade gebaut, bis die Maus weiterzieht, sagt der Text nichts
    ulong _removedAt;
    Vector2 _removedMouse;

    public override void _Ready() => AddChild(_note);
    public override IEnumerable<Rect2> Panels => [];
    /// <summary>Text an der Maus, für die Prüfung.</summary>
    internal string Note => _note.Visible ? _note.Words : "";
    internal Rect2? NoteRect => _note.Visible ? _note.GetRect() : null;

    public override void PutAway()
    {
        (_painted, _asked, _done, _from, _held) = (null, null, -1, -1, -1);
        _sure.Drop(); (_target, _aimed) = (null, (-1, default));
        _note.Visible = false;
        Ui.Map.Tint(null);
        Ui.Map.PreviewStation(default, -1, -1, false);
        Ui.Map.PreviewLine(default, -1, -1, false);
        if (Ui.Selected == null) Ui.Map.Select(-1);
    }

    public override void Refresh(double delta)
    {
        if (_layer != Ui.Layer) { _layer = Ui.Layer; _floats.Clear(); QueueRedraw(); }
        Rise(delta);
        if (Ui.Hover != _done) _done = -1;
        switch (Ui.Tool)
        {
            case BoardTool.Station: Station(Ui.Kind, Ui.Hover); break;
            case BoardTool.Line: Line(Ui.LineKind, Ui.Hover); break;
            case BoardTool.Demolish: Demolish(Ui.Hover); break;
            default: return;
        }
        if (_note.Visible) Place();
    }

    /// <summary>Wahr, wenn sich seit dem letzten Mal etwas geändert hat, was in Text oder Vorschau steht.</summary>
    bool Asks(object what)
    {
        if (!Ui.Fresh && what.Equals(_asked)) return false;
        _asked = what;
        return true;
    }

    // ---- Werk ----

    void Station(StationKind k, int cell)
    {
        var b = Board;
        var paint = (k, b.Changes, Ui.Fresh || _painted == null ? b.Map.Fields.Sum(f => f.Dug + (f.Empty ? 1_000 : 0) + (f.Percent > 5 ? 0 : 1_000)) : _painted.Value.fields);
        if (_painted != paint) { _painted = paint; Ui.Map.Tint(Steps(b, k)); }
        if (!Asks((k, cell, _done))) return;
        if (cell < 0 || cell == _done) { _note.Visible = false; Ui.Map.PreviewStation(k, -1, -1, false); return; }
        var why = Limit(b, k, cell);
        if (why != BuildLimit.None)
        {
            Ui.Map.PreviewStation(k, why == BuildLimit.Occupied ? -1 : cell, -1, false); // sonst verdeckt es, was dort steht
            var (first, more) = Reason(b, k, cell, why);
            _note.Write(first, "", more);
            return;
        }
        int to = b.Quote(k, cell).To; var bill = Ui.Realm.PriceAfterParts(b, k, cell); long cost = bill.Cash;
        Ui.Map.PreviewStation(k, cell, to, true);
        var (hint, stops) = Hint(k, cell, cost, to);
        if (hint == "") hint = FromDepot(bill);
        _note.Write(Yield(b, k, cell), BoardText.Money(cost) + (to >= 0 ? T(" mit Leitung") : ""), hint, stops);
    }

    /// <summary>„30 % aus dem Lager“, wenn die Fabrik schon Teile dafür geliefert hat.</summary>
    static string FromDepot(PartBill bill) => bill.Percent > 0 ? T($"{bill.Percent} % aus dem Lager") : "";

    static BuildLimit Limit(Board b, StationKind k, int cell) => b.IsUnlocked(k) ? b.Why(k, cell) : BuildLimit.Locked;

    /// <summary>Vier Stufen zwischen dem schlechtesten und dem besten Feld, auf dem es geht. Ist alles gleich gut, gilt die beste.</summary>
    static sbyte[] Steps(Board b, StationKind k)
    {
        var steps = new sbyte[b.Map.Count]; var mean = new int[steps.Length];
        int least = int.MaxValue, most = int.MinValue;
        for (int c = 0; c < steps.Length; c++)
        {
            if (Limit(b, k, c) != BuildLimit.None) { steps[c] = -1; continue; }
            mean[c] = b.MeanPercent(k, c);
            (least, most) = (Math.Min(least, mean[c]), Math.Max(most, mean[c]));
        }
        for (int c = 0; c < steps.Length; c++) if (steps[c] == 0) steps[c] = (sbyte)(most == least ? 3 : (mean[c] - least) * 4 / (most - least + 1));
        return steps;
    }

    /// <summary>Hängt der Ertrag vom Feld ab?</summary>
    static bool Varies(StationKind k) => k is StationKind.Wind or StationKind.Solar or StationKind.Hydro or StationKind.Tide or StationKind.Updraft or StationKind.Kite or StationKind.Lightning or StationKind.Aurora or StationKind.Algae;

    static string Yield(Board b, StationKind k, int cell) =>
        Varies(k) ? T($"im Schnitt {BoardText.Mw((double)b.PeakMw(k) * b.MeanPercent(k, cell) / 100)}") : BoardBar.PowerOf(b, k) is { Length: > 0 } text ? text : k.Spec().Name;

    static bool OnGrid(StationKind k) => k is not (StationKind.GasWell or StationKind.OilRig or StationKind.SpacePort);

    /// <summary>Dritte Zeile, nur wenn es etwas zu bedenken gibt. stops = daran liegt es, dass man nicht bauen kann.</summary>
    (string text, bool stops) Hint(StationKind k, int cell, long cost, int to)
    {
        var b = Board;
        if (cost > Ui.Sim.Money) return (T($"es fehlen {BoardText.Money(cost - Ui.Sim.Money)}"), true);
        if (to < 0 && OnGrid(k)) return (T("kein Netz in der Nähe"), true);
        var field = k == StationKind.Coal ? b.CoalNear(cell) : k is StationKind.GasWell or StationKind.OilRig ? b.Map.FieldOn(cell) : null;
        if (field is { Percent: < 50 }) return (T($"nur noch zu {field.Percent} % voll"), false);
        return k switch
        {
            StationKind.Gas => (T("braucht noch ein Rohr"), false),
            StationKind.Oil when b.Stations.All(s => s.Kind != StationKind.OilRig) => (T("braucht noch eine Ölförderung"), false),
            StationKind.Receiver when b.Satellites == 0 => (T("braucht noch Satelliten"), false),
            _ => ("", false),
        };
    }

    /// <summary>Warum es hier nicht geht: ein kurzer Satz und, wenn es hilft, ein zweiter.</summary>
    static (string first, string more) Reason(Board b, StationKind k, int cell, BuildLimit why)
    {
        int km = b.Spec.KmPerCell;
        return why switch
        {
            BuildLimit.Occupied => (T("Hier steht schon etwas"), ""),
            BuildLimit.Ground => (T("Der Boden passt nicht"), b.Map.River[cell] > 0 ? T("Hier fließt ein Fluss") : k == StationKind.Coal && b.Map.FieldOn(cell) != null ? T("Neben das Kohlefeld, nicht darauf") : ""),
            BuildLimit.Law => (T("Hier verboten"), b.OwnerOf(cell)?.Site.Law.Text() ?? ""),
            BuildLimit.NoCoal => (T("Keine Kohle in der Nähe"), T($"Höchstens {2 * km:#,0} km bis zum Kohlefeld")),
            BuildLimit.NoGas => (T("Kein Gasfeld"), ""),
            BuildLimit.NoOil => (T("Kein Ölfeld"), ""),
            BuildLimit.NoHeat => (T("Keine heiße Quelle"), ""),
            BuildLimit.NoRiver => (T("Kein Fluss"), T("Der Staudamm muss am Fluss stehen")),
            BuildLimit.NoDrop => (T("Zu flach für einen Staudamm"), ""),
            BuildLimit.NoWater => (T("Kein Wasser daneben"), k == StationKind.Algae ? T("Algen wachsen nur im Wasser") : ""),
            BuildLimit.NoHill => (T("Nur am Berg"), ""),
            BuildLimit.NoCoast => (T("Nur an der Küste"), k == StationKind.Tide ? T("Im Wasser, gleich neben dem Land") : k == StationKind.Ocean ? T("Im Wasser, nicht an Land") : ""),
            BuildLimit.TooFarOut => (T("Zu weit draußen"), ""),
            BuildLimit.TooClose => (T("Zu nah am nächsten"), k == StationKind.Waste ? T("Ein Ort hat nur Müll für eines") : T($"Mindestens {k.Spec().Apart * km:#,0} km Abstand")),
            BuildLimit.NoTown => (T("Kein Ort daneben"), ""),
            BuildLimit.TooCold => (T("Das Meer ist hier zu kalt"), ""),
            BuildLimit.NotIce => (T("Nur im Eis"), ""),
            BuildLimit.NotEquator => (T("Nur nahe am Äquator"), ""),
            BuildLimit.NeedsEmptyField => (T("Hier ist noch Gas drin"), T("Erst leer fördern")),
            BuildLimit.Locked => (T("Noch gesperrt"), BoardBar.LockedText(b, k)),
            _ => (T("Zu teuer"), ""),
        };
    }

    // ---- Abreißen ----

    /// <summary>Was ein Klick mit dem Abrisswerkzeug hier treffen würde: ein Werk, sonst eine Leitung. Orte bleiben stehen, mitten im Ort sieht man auch keine Leitung.</summary>
    object? Target(int cell, Vector2 at) => cell < 0 || Board.PlaceAt(cell)?.Cell == cell ? null : (object?)Board.StationAt(cell) ?? Ui.Map.LineAt(at);

    /// <summary>„ mit 2 Leitungen“: Was an einem Werk hängt, geht mit ihm weg und bringt nichts zurück.</summary>
    internal string GoesToo(Station s)
    {
        int Count(LineKind k) => Board.Lines.Count(l => l.Kind == k && (l.A == s.Cell || l.B == s.Cell));
        int lines = Count(LineKind.Power), pipes = Count(LineKind.Pipe);
        string wires = lines == 0 ? "" : lines == 1 ? T("einer Leitung") : T($"{lines} Leitungen"), tubes = pipes == 0 ? "" : pipes == 1 ? T("einem Rohr") : T($"{pipes} Rohren");
        return wires == "" && tubes == "" ? "" : T($" mit {wires}{(wires != "" && tubes != "" ? T(" und ") : "")}{tubes}");
    }

    void Demolish(int cell)
    {
        // Leitungen zu suchen kostet Zeit, das muss nur sein, wenn sich etwas bewegt hat
        if (Ui.Fresh || (cell, Ui.Mouse) != _aimed) (_aimed, _target) = ((cell, Ui.Mouse), Target(cell, Ui.Mouse));
        var what = _target;
        bool sure = _sure.Asks(what);
        if (!sure) _sure.Drop(); // wer weiterzieht, fängt von vorn an
        if (!Asks((cell, Ui.Mouse, sure))) return;
        switch (what)
        {
            case Station s:
                Ui.Map.Select(s.Cell);
                string back = $"+{BoardText.Money(Back(s))}", name = s.Spec.Name + GoesToo(s);
                if (sure) _note.Write(T("Nochmal klicken"), name, back, true); else _note.Write(back, "", name);
                break;
            case Line l:
                Ui.Map.Select(l);
                string kind = l.Kind == LineKind.Pipe ? T("Gasrohr") : T("Leitung");
                _note.Write(sure ? T("Nochmal klicken") : kind, sure ? kind : "", T("bringt nichts zurück"));
                break;
            default: Ui.Map.Select(-1); _note.Visible = false; break;
        }
    }

    /// <summary>So viel Geld bringt das Abreißen. Verbaute Teile kommen als Teile zurück.</summary>
    long Back(Station s) => Ui.Realm.RefundAfterParts(Board, s).Cash;

    // ---- Klick ----

    public void Use(int cell, Vector2 at)
    {
        if (cell < 0) return;
        if (Ui.Tool == BoardTool.Station)
        {
            var k = Ui.Kind;
            if (Limit(Board, k, cell) != BuildLimit.None) return;
            long cost = Ui.Realm.PriceAfterParts(Board, k, cell).Cash;
            if (!Ui.Send(CommandType.BoardBuild, cell, (int)k)) return;
            _done = cell;
            Float(cell, -cost);
        }
        else if (Ui.Tool == BoardTool.Demolish)
        {
            // Ein Doppelklick auf ein Werk soll nicht auch noch die Leitung dahinter treffen
            if (Time.GetTicksMsec() - _removedAt < 500 && at.DistanceTo(_removedMouse) < 8) return;
            bool gone = false;
            var what = _target = Target(cell, at);
            if (what != null && !_sure.Click(what)) return; // ein Werk ist teuer und steht nicht von selbst wieder da
            switch (what)
            {
                case Station s: long back = Back(s); if (gone = Ui.Send(CommandType.BoardRemove, cell)) Float(cell, back); break;
                case Line l: gone = Ui.Send(CommandType.BoardCut, l.A, l.B, l.Kind); break;
            }
            if (gone) (_removedAt, _removedMouse) = (Time.GetTicksMsec(), at);
        }
    }

    // ---- Text an der Maus ----

    /// <summary>Rechts neben die Maus, am Rand oder vor einem Kasten auf die andere Seite, notfalls darunter.</summary>
    void Place()
    {
        var mouse = Ui.Mouse / BoardUi.Unit; var size = _note.Size; var boxes = Ui.Panels.ToList();
        var best = Vector2.Zero; float least = float.MaxValue;
        bool Try(Vector2 at)
        {
            var rect = new Rect2(at, size);
            float cost = rect.Area - rect.Intersection(new Rect2(Vector2.Zero, Size)).Area + boxes.Sum(p => p.Intersection(rect).Area) + (rect.Grow(6).HasPoint(mouse) ? size.X * size.Y : 0);
            if (cost < least - 1) (least, best) = (cost, at);
            return cost <= 0;
        }
        IEnumerable<Vector2> Spots()
        {
            var spots = new Vector2[] { new(20, -28), new(-20 - size.X, -28), new(20, -size.Y - 20), new(-20 - size.X, -size.Y - 20), new(20, 24), new(-20 - size.X, 24) };
            foreach (var s in spots) yield return mouse + s;
            // Überall liegt etwas im Weg: gleich daneben, wo die Kästen aufhören, das Nächste zuerst
            var xs = spots.Select(s => mouse.X + s.X).Concat(boxes.SelectMany(b => new[] { b.Position.X - size.X - 6, b.End.X + 6 })).Distinct().ToList();
            var ys = spots.Select(s => mouse.Y + s.Y).Concat(boxes.SelectMany(b => new[] { b.Position.Y - size.Y - 6, b.End.Y + 6 })).Distinct().ToList();
            foreach (var at in xs.SelectMany(x => ys.Select(y => new Vector2(x, y))).OrderBy(at => (at + size / 2).DistanceSquaredTo(mouse))) yield return at;
        }
        Spots().Any(Try);
        _note.Position = best.Clamp(Vector2.Zero, (Size - size).Max(Vector2.Zero)).Round();
    }

    // ---- Geld, das kurz aufsteigt ----

    const float Lasts = 1.5f;
    readonly List<(int cell, string text, float age)> _floats = new();

    void Float(int cell, long money) { if (money != 0) _floats.Add((cell, (money > 0 ? "+" : "−") + BoardText.Money(Math.Abs(money)), 0)); }

    void Rise(double delta)
    {
        if (_floats.Count == 0) return;
        for (int i = _floats.Count - 1; i >= 0; i--) { var f = _floats[i]; f.age += (float)delta; if (f.age > Lasts) _floats.RemoveAt(i); else _floats[i] = f; }
        QueueRedraw();
    }

    public override void _Draw()
    {
        foreach (var (cell, text, age) in _floats)
        {
            if (Ui.Layer == null || cell >= Board.Map.Count || !Ui.Map.InView(cell)) continue;
            float part = age / Lasts, wide = UiTheme.SemiBold.GetStringSize(text, HorizontalAlignment.Left, -1, 18).X, ink = Math.Min(1, (1 - part) * 2.2f);
            var at = (Ui.Map.PointOf(cell) / BoardUi.Unit + new Vector2(-wide / 2, -Ui.Map.CellSize / BoardUi.Unit * 0.5f - 6 - 26 * (1 - (1 - part) * (1 - part)))).Round();
            DrawStringOutline(UiTheme.SemiBold, at, text, HorizontalAlignment.Left, -1, 18, 6, new Color(0.08f, 0.09f, 0.11f, ink * 0.8f));
            DrawString(UiTheme.SemiBold, at, text, HorizontalAlignment.Left, -1, 18, new Color(UiTheme.Text, ink));
        }
    }
}
