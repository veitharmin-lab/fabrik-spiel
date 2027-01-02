using System;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Übergang, wenn eine neue Ebene aufgeht: Die Leisten blenden aus, die Kamera zieht hinaus, der Nebel weicht (das macht die Karte selbst), und zwei Zeilen
/// Schrift sagen, was geschafft ist. Dasselbe ohne Nebel, wenn die ganze Welt Strom hat. Jede Taste und jeder Klick überspringt die Schrift, das Mausrad erst nach ein paar Sekunden.
/// </summary>
public partial class BoardOpening : BoardPart
{
    const double TextAt = 1.2, Fade = 0.5, Shown = 6; // Sekunden: wann die Schrift kommt, wie lange sie braucht, wann sie frühestens geht
    const double Read = 4;     // ab dann überspringt auch das Mausrad die Schrift
    const double Rest = 0.6;   // so lange nach dem Überspringen gilt Esc noch der Schrift
    const double Longest = 25; // falls die Karte einmal nicht fertig wird

    readonly Label _title = Line(44, 10), _text = Line(24, 7);
    Realm? _realm;           // andere Welt geladen, dann ist nichts neu aufgegangen
    int _top;
    ExamState _exam;
    Layer? _to, _after;      // _after: übersprungen, aber die Karte ist noch unterwegs dorthin
    double _time, _gone;     // Sekunden seit dem Anfang, davon seit die Schrift geht
    int _calls;              // die Karte merkt erst beim nächsten Rechnen, dass die Ebene offen ist
    float _hud = 1;
    /// <summary>Wie weit die Leisten und Schilder gerade da sind, 0 bis 1.</summary>
    public float Bars => _hud;

    /// <summary>Kurze Meldung über der Fabrik oder einer anderen Karte.</summary>
    public Action<string>? Tell;

    /// <summary>Solange die Schrift läuft, gehören ihr alle Eingaben.</summary>
    public bool Busy => _to != null;
    /// <summary>Die Schrift ist weg, die Bedienung aber noch nicht da. Noch einmal Esc soll dann nicht in die Fabrik zurückführen.</summary>
    public bool Settling => _after != null;

    static Label Line(int size, int edge)
    {
        var l = BoardMoney.Word(size, size > 30, UiTheme.Text);
        l.AddThemeConstantOverride("outline_size", edge);
        l.AddThemeColorOverride("font_outline_color", new Color("14181d"));
        l.HorizontalAlignment = HorizontalAlignment.Center;
        l.Modulate = Colors.Transparent;
        return l;
    }

    public BoardOpening() { AddChild(_title); AddChild(_text); }

    /// <summary>Wo alles anfing, für den Schluss.</summary>
    internal static string Beginning(Realm r) => T($"Angefangen hat alles in {r.MapOf(Layer.Country).Places[0].Title}.");

    /// <summary>Läuft in _Process, denn während der Nebel zieht, gibt es keine Ebene, die man vor sich hat.</summary>
    public override void Refresh(double delta) { }

    public override void _Process(double delta)
    {
        var realm = Ui.Realm;
        int top = realm.Boards.Count();
        var exam = realm[Layer.Planet]?.Exam ?? ExamState.Locked;
        if (realm == _realm && !Busy)
        {
            if (top > _top) Start((Layer)(top - 1), top == 1 ? realm.MapOf(Layer.Continent).Places[0].Title : T($"{realm.Top!.Places[0].Name} ist versorgt"), Waiting(realm.Top!)); // dass die Region versorgt ist, stand schon in der Fabrik
            else if (realm.EndingDue)
            {
                // Wer gerade woanders ist, bekommt nur eine kurze Meldung und die Schrift, sobald er den Planeten das nächste Mal vor sich hat
                if (Ui.Layer == Layer.Planet && Ui.IsVisibleInTree()) { Ui.Sim.Do(CommandType.BoardExam, b: 1, c: (int)Layer.Planet); Start(Layer.Planet, T("Die ganze Welt hat Strom"), Beginning(realm)); }
                else if (_exam == ExamState.Running) Tell?.Invoke(T("Die ganze Welt hat Strom"));
            }
        }
        (_realm, _top, _exam) = (realm, top, exam);
        if (_to is { } to)
        {
            Fly(to, delta);
            if (_gone == 0 && _time > Shown && (Ui.Map.Active == to || _time > Longest)) _gone = _time;
            float ink = Mathf.SmoothStep(0, 1, (float)Math.Clamp((_time - TextAt) / Fade, 0, 1)) * (_gone == 0 ? 1 : 1 - Mathf.SmoothStep(0, 1, (float)Math.Clamp((_time - _gone) / Fade, 0, 1)));
            _title.Modulate = _text.Modulate = new Color(1, 1, 1, ink);
            var size = Ui.Size;
            (_title.Position, _title.Size) = (new Vector2(0, size.Y - 192), new Vector2(size.X, 0));
            (_text.Position, _text.Size) = (new Vector2(0, size.Y - 136), new Vector2(size.X, 0));
            if (_gone > 0 && _time > _gone + Fade) Skip();
        }
        else if (_after is { } on)
        {
            if (Ui.Layer == on && _time > Rest || _time > Longest) _after = null; else Fly(on, delta);
        }
        // Die Leisten kommen erst wieder, wenn die neue Karte frei ist
        float goal = Busy ? 0 : 1;
        if (_hud == goal || goal == 1 && Ui.Layer == null) return;
        Dim(Mathf.MoveToward(_hud, goal, (float)delta / 0.6f));
    }

    void Dim(float share)
    {
        _hud = share;
        foreach (var p in Ui.GetChildren().OfType<BoardPart>()) if (p != this) p.Modulate = new Color(1, 1, 1, share);
    }

    void Fly(Layer to, double delta)
    {
        _time += delta;
        if (_calls-- > 0 || Ui.Map.Active != to && (int)_time != (int)(_time - delta)) Ui.Map.FlyTo(to); // ist die Karte noch nicht gemalt, geht es erst etwas später
    }

    static string Waiting(Board b) => T($"{b.Places.Count(p => !p.Own)} weitere {b.Spec.PlacesName} warten auf Strom");

    void Start(Layer to, string title, string text)
    {
        (_to, _after, _time, _gone, _calls) = (to, null, 0, 0, 3);
        (_title.Text, _text.Text) = (title, text);
        if (Ui.Layer == null) Dim(0); // aus der Fabrik heraus waren die Leisten noch gar nicht da
        MouseFilter = MouseFilterEnum.Stop; // auch unsichtbare Knöpfe sollen jetzt nichts abbekommen
    }

    public override void _GuiInput(InputEvent ev) { if (ev is InputEventMouseButton { Pressed: true } m) { if (Skips(m)) Skip(); AcceptEvent(); } }
    /// <summary>Das Mausrad überspringt die Schrift erst, wenn man sie lesen konnte: Wer hinauszoomt, dreht im selben Augenblick noch weiter und sähe sie sonst nie.</summary>
    internal bool Skips(InputEventMouseButton m) => m.ButtonIndex is MouseButton.Left or MouseButton.Right or MouseButton.Middle || _time > Read;

    /// <summary>Schrift weg, weiter geht es. Der Nebel zieht zu Ende, bauen darf man schon.</summary>
    public void Skip()
    {
        if (_to != null) (_after, _time) = (_to, 0);
        _to = null;
        Ui.Map.Hurry();
        _title.Modulate = _text.Modulate = Colors.Transparent;
        MouseFilter = MouseFilterEnum.Ignore;
    }
    /// <summary>Der Spieler fährt selbst weiter, dann bringt ihn hier nichts mehr zurück.</summary>
    public void LetGo() => _after = null;
}
