using System;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Leitungen und Rohre: auf einem Knoten drücken, ziehen und auf dem anderen loslassen, oder beide nacheinander anklicken.
// Beim Anklicken geht es vom Ende gleich weiter, bis Esc, Rechtsklick oder noch ein Klick auf dasselbe Ende.
public partial class BoardHand
{
    int _from = -1; // hier fängt die Leitung an
    int _held = -1; // auf diesem Knoten ist die Maustaste unten

    /// <summary>Wird gerade mit gedrückter Taste gezogen? Dann darf sich die Karte nicht mitbewegen.</summary>
    public bool Drawing => _held >= 0;

    /// <summary>Ende einer Leitung unter der Maus oder gleich daneben, höchstens anderthalb Felder weit. -1 = keins.</summary>
    int NodeAt(LineKind kind, int cell)
    {
        var b = Board;
        if (cell < 0) return -1;
        if (b.StationAt(cell) != null) return b.Ends(kind, cell) ? cell : -1;
        if (b.PlaceAt(cell) is { } p) return b.Ends(kind, p.Cell) ? p.Cell : -1;
        int best = -1;
        foreach (int c in b.Map.Around(cell)) if (b.Ends(kind, c) && (best < 0 || b.Map.Distance(cell, c) < b.Map.Distance(cell, best))) best = c;
        return best;
    }

    string NameOf(int cell) => Board.StationAt(cell)?.Spec.Name ?? Board.PlaceAt(cell)?.Name ?? "";

    void Line(LineKind kind, int cell)
    {
        var b = Board;
        if (_from >= 0 && !b.Ends(kind, _from)) _from = -1;
        if (!Asks((kind, cell, _from, _held, _done))) return;
        int node = NodeAt(kind, cell), from = _held >= 0 && node != _held ? _held : _from; // wer einen anderen Knoten drückt und wegzieht, fängt dort neu an
        Ui.Map.Select(node >= 0 ? node : from);
        if (cell < 0 || from < 0 || node == from) Ui.Map.PreviewLine(kind, -1, -1, false);
        if (cell < 0 || cell == _done) { _note.Visible = false; return; }
        if (from < 0)
        {
            if (node >= 0 && b.StationAt(node) != null) _note.Write(NameOf(node)); // am Ort steht schon sein Schild
            else if (node < 0 && b.StationAt(cell) is { } s) _note.Write(kind == LineKind.Pipe ? T("Hier kann kein Rohr enden") : T("Hier kann keine Leitung enden"), "", kind == LineKind.Pipe ? "" : T($"{s.Spec.Name}: hängt nicht am Stromnetz"));
            else if (node < 0 && kind == LineKind.Pipe && !b.Stations.Any(o => b.Ends(kind, o.Cell))) _note.Write(T("Noch keine Gasbohrung"));
            else _note.Visible = false;
            return;
        }
        if (node == from) { if (b.StationAt(node) != null) _note.Write(NameOf(node)); else _note.Visible = false; return; }
        int to = node >= 0 ? node : cell, length = b.Map.Distance(from, to);
        bool far = length > LineRules.MaxCells * 100, ok = node >= 0 && b.CanJoin(kind, from, node);
        Ui.Map.PreviewLine(kind, from, to, ok);
        string km = BoardText.Km(b, length);
        if (far) { _note.Write(T("Zu weit"), "", T($"{km}, höchstens {LineRules.MaxCells * b.Spec.KmPerCell:#,0} km")); return; }
        if (node < 0) { _note.Write(km, "", kind == LineKind.Pipe ? T("hier kann keins enden") : T("hier kann keine enden")); return; }
        if (!ok) { _note.Write(T("Gibt es schon")); return; }
        var bill = Ui.Realm.PriceAfterParts(kind, b.LineCost(kind, from, node)); long cost = bill.Cash, missing = cost - Ui.Sim.Money;
        _note.Write(km, cost == 0 ? T("kostet nichts") : BoardText.Money(cost), missing > 0 ? T($"es fehlen {BoardText.Money(missing)}") : FromDepot(bill), missing > 0);
    }

    /// <summary>Taste herunter. Wahr, wenn dort eine Leitung anfangen oder enden kann, sonst verschiebt man die Karte.</summary>
    public bool Begin(int cell)
    {
        int node = NodeAt(Ui.LineKind, cell);
        if (node < 0) return false;
        _held = node;
        _again = _from == node;
        if (_from < 0) _from = node;
        return true;
    }
    bool _again; // die Taste ging auf dem Knoten herunter, an dem man schon hing

    /// <summary>Taste wieder oben. Wahr, wenn das Loslassen zu einer Leitung gehörte.</summary>
    public bool End(int cell)
    {
        if (_held < 0) return false;
        int start = _held, node = NodeAt(Ui.LineKind, cell);
        _held = -1;
        if (node != start) { if (node >= 0) Join(start, node); _from = -1; } // gezogen
        else if (_from == start) { if (_again) _from = -1; } // erster Klick, oder noch einmal auf dasselbe Ende
        else if (Join(_from, start)) _from = start; // zweiter Klick, gleich weiter vom neuen Ende
        return true;
    }

    bool Join(int a, int b)
    {
        var kind = Ui.LineKind;
        if (!Board.CanJoin(kind, a, b)) return false;
        long cost = Ui.Realm.PriceAfterParts(kind, Board.LineCost(kind, a, b)).Cash;
        if (!Ui.Send(CommandType.BoardJoin, a, b, kind)) return false;
        Float(b, -cost);
        return true;
    }

    /// <summary>Über einer Leiste losgelassen: Das erfährt die Karte nicht mehr, die Leitung ist trotzdem abgebrochen.</summary>
    public override void _Input(InputEvent ev)
    {
        if (_held >= 0 && ev is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } up && Ui.Covers(up.Position)) _held = _from = -1;
    }

    /// <summary>Esc lässt erst den Anfang los, dann das Werkzeug.</summary>
    public override bool Back()
    {
        if (_from < 0 && _held < 0) return false;
        _held = _from = -1;
        return true;
    }
}
