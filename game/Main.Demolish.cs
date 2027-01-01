using System;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Abreißen. Die rechte Maustaste nimmt mit leerer Hand einzelne Gebäude und streicht über Bänder, Kabel und Rohre. Mit dem Abrisswerkzeug
// nimmt ein Klick ein Teil, und wer zieht, markiert einen Bereich. Der verschwindet erst, wenn man es in der Übersicht daneben bestätigt.
public partial class Main
{
    const float Steady = 6; // so viele Pixel darf die Maus bei einem Klick verrutschen
    Vector2I? _clearFrom; Vector2 _clearMouse; // erste Ecke, solange die Taste gedrückt ist
    object? _clearPart; // worauf dabei gedrückt wurde: das Teil oder der Auftrag
    bool _clearWide, _clearClosed; // schon gezogen, und: dieser Klick hat nur eine offene Auswahl geschlossen
    (Vector2I From, Vector2I To)? _area; // fertig aufgezogen, wartet auf die Antwort

    /// <summary>Der Bereich, der gerade aufgezogen wird oder auf die Antwort wartet, mit allem, was darin abgerissen würde.</summary>
    internal Clearing? Clearing { get; private set; }
    /// <summary>Er liegt fest, daneben steht die Übersicht mit der Frage.</summary>
    internal bool ClearingAsks => _area != null && Clearing != null;
    /// <summary>Seine beiden Ecken, wie sie gezogen wurden.</summary>
    internal (Vector2I From, Vector2I To)? ClearingArea => _area;

    /// <summary>Nur für Prüfläufe: wie aufgezogen und losgelassen, auch dort, wo eine Leiste die Maus abfängt.</summary>
    internal void MarkArea(Vector2I from, Vector2I to) => _area = (OnMapCell(from), OnMapCell(to));

    Vector2I OnMapCell(Vector2I c) => c.Clamp(Vector2I.Zero, new Vector2I(Sim.Width - 1, Sim.Height - 1));

    /// <summary>In jedem Bild neu: Was die Übersicht sagt, stimmt so immer mit dem überein, was ein Klick auf „Abreißen“ jetzt täte.</summary>
    void StepClearing()
    {
        if (Tool != Tool.Demolish || IsFar || Traveling) { _clearFrom = null; _area = null; }
        if (_clearFrom is { } start) _clearWide |= OnMapCell(Hover) is var at && at != start && (_mouse.DistanceTo(_clearMouse) > Steady || (at - start).Abs() is var way && Math.Max(way.X, way.Y) > 1); // auch wer mit ruhiger Maus weiterläuft, zieht
        var ends = _area ?? (_clearFrom is { } from && _clearWide ? (from, OnMapCell(Hover)) : null);
        Clearing = ends is var (a, b) ? Sim.ClearingOf(a.X, a.Y, b.X, b.Y) : null;
        if (_area != null && Clearing!.Count == 0) { _area = null; Clearing = null; } // inzwischen ist alles weg
    }

    void BeginClearing()
    {
        _clearClosed = DropClearing();
        (_clearFrom, _clearMouse, _clearWide, _clearPart) = (OnMapCell(Hover), _mouse, false, UnderMouse);
    }

    /// <summary>Losgelassen: Ohne Ziehen war es ein Klick auf ein einzelnes Teil.</summary>
    void FinishClearing()
    {
        if (_clearFrom is not { } from) return;
        Hover = WorldView.ToCell(MouseWorld);
        StepClearing();
        var found = Clearing; bool wide = _clearWide;
        _clearFrom = null; Clearing = null;
        if (!wide) { if (!_clearClosed && _clearPart != null && ReferenceEquals(UnderMouse, _clearPart)) { SetRemoving(true); RemoveAtMouse(); SetRemoving(false); } return; }
        if (found is { Count: > 0 }) { _area = (from, OnMapCell(Hover)); Clearing = found; return; }
        _view.Popup(found is { Marked: > 0 } ? T("schon vorgemerkt") : found is { Hidden: > 0 } ? T("außer Sicht") : T("hier steht nichts"), MouseWorld);
    }

    /// <summary>Auswahl verwerfen, ohne etwas abzureißen. Wahr, wenn es eine gab.</summary>
    internal bool DropClearing()
    {
        bool was = _area != null || _clearFrom != null && _clearWide;
        _area = null; _clearFrom = null; Clearing = null;
        return was;
    }

    /// <summary>Die Antwort war ja.</summary>
    internal void ConfirmClearing()
    {
        if (_area is not var (a, b)) return;
        DropClearing();
        Sim.Do(CommandType.RemoveArea, a.X, a.Y, c: b.Y * Sim.Width + b.X);
    }

    // ---- Einzelnes ----

    object? UnderMouse => (object?)CancelTarget ?? DemolishTarget;

    /// <summary>Was das Abrisswerkzeug gerade treffen würde.</summary>
    internal Entity? DemolishTarget => _view.Pick(MouseWorld);

    /// <summary>Der Auftrag unter der Maus, den ein Klick zurücknähme: erst ein vorgemerkter Abriss, dann Geplantes.</summary>
    internal Order? CancelTarget => DemolishTarget is { } e && Sim.OrderOn(e.Kind, e.X, e.Y) is { Type: OrderType.Remove } marked ? marked
        : Sim.OrderAt(Hover.X, Hover.Y) is { Type: not OrderType.Remove } planned ? planned : null;

    /// <summary>Was liegt und fast nichts kostet, darf man überstreichen. Alles andere braucht für jedes Stück einen eigenen Klick.</summary>
    enum Brush : byte { None, Belts, Cables, Pipes }
    Brush _brush;
    static Brush BrushOf(EntityKind k) => World.IsBelting(k) ? Brush.Belts : k == EntityKind.Cable ? Brush.Cables : k == EntityKind.Pipe ? Brush.Pipes : Brush.None;

    void SetRemoving(bool on) => (_removing, _lastRemoved, _brush) = (on, null, Brush.None);

    /// <summary>
    /// Geplantes sofort streichen, Gebautes abreißen oder vormerken. Je Feld nur einmal, solange die Taste gedrückt ist. Ein Strich bleibt bei dem, womit er
    /// anfing: Wer Kabel wegnimmt, verliert dabei weder das Band daneben noch das Kraftwerk am Ende.
    /// </summary>
    void RemoveAtMouse()
    {
        if (_lastRemoved == Hover) return;
        bool first = _lastRemoved == null;
        _lastRemoved = Hover;
        // Im Strich zählt nur noch, was zu ihm gehört: Ein vorgemerktes Band unter dem Kabel hält ihn nicht auf
        var order = _brush switch { Brush.Cables => Sim.OrderOn(EntityKind.Cable, Hover.X, Hover.Y), Brush.Pipes => Sim.OrderOn(EntityKind.Pipe, Hover.X, Hover.Y), Brush.Belts => Sim.OrderOn(EntityKind.Belt, Hover.X, Hover.Y), _ => CancelTarget };
        if (order is { } o)
        {
            var kind = BrushOf(o.Kind); bool marked = o.Type == OrderType.Remove;
            if (!first && (marked || o.Site > 0 || kind == Brush.None || _brush != Brush.None && _brush != kind)) return;
            if (marked || kind == Brush.Cables) Sim.Do(CommandType.Cancel, o.X, o.Y, c: o.Kind == EntityKind.Cable ? Command.Wire : 0);
            else if (ReferenceEquals(Sim.OrderAt(Hover.X, Hover.Y), o)) Sim.Do(CommandType.Cancel, Hover.X, Hover.Y);
            if (marked || o.Site > 0 || kind == Brush.None) _removing = false; // der ganze Bauplan ist weg, was davon schon steht, reißt man nicht aus Versehen gleich mit ab
            else _brush = kind;
            return;
        }
        var e = _brush switch { Brush.Cables => Sim.CableAt(Hover.X, Hover.Y), Brush.Pipes => Sim.Top(Hover.X, Hover.Y) as Pipe, Brush.Belts => Sim.At(Hover.X, Hover.Y), _ => DemolishTarget };
        if (e == null || !World.CanRemove(e)) return;
        var stroke = BrushOf(e.Kind);
        if (!first && (stroke == Brush.None || _brush != Brush.None && stroke != _brush)) return;
        if (Sim.Do(CommandType.Remove, e.X, e.Y, c: LayerOf(e)) == 0 && first) _view.Popup(T("außer Sicht"), MouseWorld);
        if (stroke == Brush.None) _removing = false; else _brush = stroke;
    }

    /// <summary>Weg kommt genau das, worauf die Maus zeigt: auf dem Kabel das Kabel, daneben das Band darunter.</summary>
    static int LayerOf(Entity e) => e is Cable ? Command.Wire : 0;
}
