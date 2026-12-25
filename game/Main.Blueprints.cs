using System;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Baupläne: Bereich umranden, er liegt danach gleich in der Hand und lässt sich beliebig oft hinlegen.
public partial class Main
{
    /// <summary>Der Bauplan in der Hand, null = keiner.</summary>
    public Blueprint? Held { get; private set; }
    /// <summary>So gedreht, wie er gerade liegt.</summary>
    public Blueprint? HeldTurned => Held?.Turned(BuildDir);
    Vector2I? _markFrom;

    /// <summary>Die Maus sitzt in der Mitte des Bauplans.</summary>
    public Vector2I HeldCorner => HeldTurned is { } b ? Hover - new Vector2I(b.Width / 2, b.Height / 2) : Hover;

    /// <summary>Der umrandete Bereich in Feldern, ohne gedrückte Maus das Feld unter ihr.</summary>
    public Rect2I Marked
    {
        get
        {
            const int most = BlueprintRules.MaxSide - 1;
            var a = _markFrom ?? Hover;
            var b = new Vector2I(Math.Clamp(Hover.X, a.X - most, a.X + most), Math.Clamp(Hover.Y, a.Y - most, a.Y + most));
            var from = a.Min(b).Clamp(Vector2I.Zero, new Vector2I(Sim.Width - 1, Sim.Height - 1));
            return new Rect2I(from, a.Max(b).Clamp(Vector2I.Zero, new Vector2I(Sim.Width - 1, Sim.Height - 1)) - from + Vector2I.One);
        }
    }

    public void StartMarking() { if (Sim.BlueprintsFree) Select(Tool.Mark); }

    public void TakeBlueprint(Blueprint plan)
    {
        Tool = Tool.None;
        Select(Tool.Blueprint);
        Held = plan;
        BuildDir = Dir.East; // so, wie er gemerkt wurde
    }

    public void DeleteBlueprint(Blueprint plan)
    {
        if (Held == plan) Select(Tool.None);
        Sim.Do(CommandType.DeleteBlueprint, c: NumberOf(plan));
    }

    int NumberOf(Blueprint plan) { for (int i = 0; i < Sim.Blueprints.Count; i++) if (Sim.Blueprints[i] == plan) return i; return -1; }

    void FinishMarking()
    {
        if (_markFrom == null) return;
        var r = Marked;
        _markFrom = null;
        int n = Sim.Do(CommandType.SaveBlueprint, r.Position.Y * Sim.Width + r.Position.X, (r.End.Y - 1) * Sim.Width + r.End.X - 1);
        if (n > 0) { _view.Popup(T("Bauplan gemerkt"), MouseWorld); TakeBlueprint(Sim.Blueprints[n - 1]); }
        else _view.Popup(Sim.Capture(r.Position.X, r.Position.Y, r.End.X - 1, r.End.Y - 1) != null ? T("Speicher für Baupläne ist voll")
            : r.Size == Vector2I.One ? T("mit der Maus einen Bereich aufziehen") : T("hier steht nichts"), MouseWorld);
    }

    void PlaceHeld()
    {
        if (Held == null) return;
        var at = HeldCorner;
        if (Sim.Do(CommandType.PlaceBlueprint, at.X, at.Y, dir: BuildDir, c: NumberOf(Held)) != 0) return;
        _view.Popup(_view.HeldInSight ? T("hier gibt es nichts zu bauen") : T("zu weit weg"), MouseWorld);
        Sounds.Play(this, "geht_nicht");
    }
}
