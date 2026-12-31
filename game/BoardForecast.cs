using System;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Vorschau auf den nächsten Tag, klein und groß, mit dem Streifen der Prüfung. Der Streifen hängt unten am kleinen Kasten, denn dort sieht man ohnehin,
/// ob der Strom reicht. Ist die große Vorschau offen, steht die Prüfung in deren Kopfzeile.
/// </summary>
public partial class BoardForecast : BoardPart
{
    const float Wide = 560, High = 84, Frame = 16, Gap = 14, BarRoom = 126; // so viel braucht die Bauleiste unten
    static readonly Color Rule = new("3f4954"), Groove = new("14181d");

    ForecastDay? _day;
    Board? _of;        // zu diesem Brett gehört _day
    bool _try;         // die Maus liegt auf dem Knopf, also so zeichnen, als liefe schon die Prüfung
    double _wait;      // so lange wird noch nicht neu gerechnet
    bool _due;         // seit dem letzten Mal ist etwas passiert
    Exam _exam = new("");
    bool _open;
    /// <summary>Fehlen der Prüfung Kunden, führt der Knopf zu den Konkurrenten, denn dort holt man sie.</summary>
    public Action? Rivals;
    bool Few => !Board.MarketReady && (Board.Exam is ExamState.Ready or ExamState.Failed || Waits);
    /// <summary>Sie war schon bereit, aber jetzt wächst wieder ein Ort, etwa der eines neuen Partners.</summary>
    bool Waits => Board.Exam == ExamState.Locked && Board.ExamKnown;

    public BoardForecast() { BuildSmall(); BuildBig(); }

    public override void Refresh(double delta)
    {
        if (_of != Board) (_open, _try, _cause, _cut, _anyway) = (false, false, "", false, false);
        if (_open && (Ui.Tool != BoardTool.None || Ui.Selected != null || Overlapped)) _open = false; // man macht etwas anderes
        bool any = Board.Places.Any(p => p.Connected && !p.Own) || Board.ExamKnown && Look().Title != "", exam = false; // wer alles selbst baut, muss trotzdem an die Prüfung kommen
        foreach (var b in _buttons) exam |= b.IsVisibleInTree() && !b.Disabled && b.IsHovered() && !Few && Board.Exam is ExamState.Ready or ExamState.Failed;
        _wait -= delta; if (Ui.Fresh) _due = true;
        if (any && (_of != Board || _try != exam || _exam.State != Board.Exam || _due && _wait <= 0 && !Ui.Fresh)) { _day = new ForecastDay(Board, exam); (_wait, _due, _stale) = (2, false, true); }
        (_of, _try) = (Board, exam);
        if (Ui.Fresh || _exam.State != Board.Exam) { Watch(); _exam = Look(); _stale = true; }
        _small.Visible = any && !_open && !Ui.Part<BoardDetails>().Crowded;
        _big.Visible = any && _open;
        if (any) { if (_open) PlaceBig(); else PlaceSmall(); }
    }
    /// <summary>Für die Prüfung: Überschrift und Dunkelzeit kommen sich nicht in die Quere.</summary>
    internal bool Tidy => !_dark.Visible || _title.Position.X + WideOf(_title.Text, 20, true) + 8 <= _dark.Position.X || _title.Position.Y + 24 <= _dark.Position.Y;

    int _keys = -1;
    bool _stale; // Zahlen sind neu, der sichtbare Kasten muss sie noch zeigen

    /// <summary>Hat sich etwas anderes über die große Vorschau gelegt, etwa eine Reihe der Bauleiste?</summary>
    bool Overlapped => _big.Visible && Ui.GetChildren().OfType<BoardPart>().Any(p => p != this && p is not BoardMoney and not BoardPlates && p.Visible && p.Panels.Any(r => r.Intersects(_big.GetRect().Grow(-4))));

    /// <summary>Für die Schilder: Die große Vorschau ist nur kurz offen, die kleine immer.</summary>
    internal void AddTo(System.Collections.Generic.List<Rect2> boxes, System.Collections.Generic.List<Rect2> over)
    {
        if (_big.Visible) over.Add(_big.GetRect()); else if (_small.Visible) boxes.Add(_small.GetRect());
    }

    bool Usable => _small.Visible || _big.Visible || Ui.Part<BoardDetails>().Crowded;
    void Toggle()
    {
        if (!Usable) return;
        if (!_open) { Ui.PutAway(); Ui.Select(null); for (int i = 0; i < 4 && Ui.Back(); i++) { } } // was sonst offen ist, geht zu
        _open = !_open; _stale = true;
    }
    public override bool Key(Key key) { if (Settings.ActOf(key) != Act.Forecast || !Usable) return false; Toggle(); return true; }
    public override bool Back() { if (!_open) return false; _open = false; _stale = true; return true; }

    // ---- Prüfung in Worten ----

    /// <param name="Title">Leer = es gibt gerade nichts zu sagen</param>
    /// <param name="Text">Darunter, höchstens zwei kurze Sätze</param>
    /// <param name="Button">Leer = kein Knopf</param>
    /// <param name="Dark">So viele Sekunden war es schon dunkel, -1 = nicht zeigen</param>
    /// <param name="Rivals">Der Knopf führt zu den Konkurrenten</param>
    sealed record Exam(string Title, string Text = "", string Button = "", bool Ready = true, int Dark = -1, ExamState State = ExamState.Locked, bool Rivals = false);

    /// <summary>„40 Sekunden“, „1 Minute“, „12 Minuten“. Angefangene Minuten zählen ganz.</summary>
    internal static string Span(long seconds) => seconds <= 0 ? T("1 Sekunde") : seconds < 60 ? T($"{seconds} Sekunde{(seconds == 1 ? "" : "n")}") : seconds == 60 ? T("1 Minute") : T($"{(seconds + 59) / 60} Minuten");
    static long Until(long tick, long now) => (tick - now + World.TicksPerSecond - 1) / World.TicksPerSecond;

    Exam Look()
    {
        var b = Board; var spec = b.Spec; string name = spec.Exam;
        var e = b.Exam switch
        {
            ExamState.Ready => new(name, Missing() ?? spec.ExamText, T("Prüfung starten"), Missing() == null),
            ExamState.Locked when Waits => new(name, Missing() ?? spec.ExamText, T("Prüfung starten"), false),
            ExamState.Coming => new(T($"{name}{(spec.Layer == Layer.Planet ? "," : "")} in {Span(Until(b.ExamStart, b.Now))}"), spec.Layer switch
            {
                Layer.Country => T("Keine Region darf dunkel werden"), Layer.Continent => T("Dann fallen Leitungen aus"), _ => T("Mitten im Sonnensturm"),
            }),
            ExamState.Running => new Exam(T($"{name}, noch {Span(Until(b.ExamStart + Board.ExamLength, b.Now))}"), spec.Layer == Layer.Continent ? Outage() : "", Dark: b.ExamDark),
            ExamState.Failed => new(b.ExamWorst is not { } w ? T("Es war zu lange dunkel") : b.ExamWorstSeconds > Board.ExamSlack ? T($"{w.Name} war zu lange dunkel") : T("Es war zu oft dunkel"),
                Missing() ?? Reason(), T("Noch einmal"), Missing() == null),
            ExamState.Passed => Done(),
            _ => new Exam(""),
        };
        if (Few) e = e with { Button = T("Konkurrenten"), Ready = true, Rivals = true };
        return e with { State = b.Exam };
    }

    string _cause = ""; // woran es lag, nur wenn man zugesehen hat
    bool _cut;    // es fehlte erst, als eine Leitung ausfiel
    bool _anyway; // es war in dieser Prüfung auch dunkel, während alle Leitungen hielten

    /// <summary>Schaut während der Prüfung hin, warum es dunkel ist. Der Rechenkern merkt sich nur, wo und wie viel gefehlt hat.</summary>
    void Watch()
    {
        if (Board.Exam == ExamState.Coming) (_cause, _cut, _anyway) = ("", false, false);
        if (Board.Exam != ExamState.Running || _day == null || !Board.Places.Any(Dark)) return;
        if (Board.Broken != null) { _cut = !_anyway; return; }
        (_cut, _anyway) = (false, true);
        if (Board.ExamWorst is not { } worst || !Dark(worst)) return; // der Satz nennt später genau diesen Ort
        var stores = Board.Stations.Where(s => s.Spec.IsStore).ToList();
        // Gäbe es genug Strom und es fehlt trotzdem etwas, kommt er nicht durch
        _cause = Board.OtherNetHelps(worst) ? T("Ein anderes Netz hätte genug gehabt") : (_day.At[0].Missing - _day.At[0].Jam) * 100L <= _day.At[0].Demand && Board.Lines.Any(BoardUi.IsFull) ? T("Eine Leitung war zu voll") : stores.Count > 0 && stores.Sum(s => s.Stock) * 20 < stores.Sum(Board.StoreRoom) ? T("Die Speicher waren leer") : "";
    }

    static bool Dark(Place p) => !p.Own && p.SuppliedMw * 100L < p.DemandMw * 99L;

    string Reason()
    {
        if (Board.ExamWorst is not { } w || Board.ExamGapMw == 0) return T($"Mehr als {Board.ExamSlack} Sekunden waren es zusammen.");
        string gap = T($"Es fehlten bis zu {BoardText.Mw(Board.ExamGapMw)}.");
        if (_cut) return T($"Als eine Leitung ausfiel, fehlten {BoardText.Mw(Board.ExamGapMw)}. Eine zweite Leitung hilft.");
        return Board.ExamWorstSeconds <= Board.ExamSlack ? T($"Am längsten in {w.Name}. {(_cause != "" ? $"{_cause}." : gap)}") : _cause != "" ? $"{gap} {_cause}." : gap;
    }

    /// <summary>Was der Prüfung noch fehlt, null = sie kann beginnen. Orte eines neuen Partners und neue eigene Regionen wachsen erst noch fertig.</summary>
    string? Missing()
    {
        if (!Board.MarketReady) return Market();
        var left = Board.Places.Where(p => !p.Built && !p.Held).ToList(); bool all = left.All(p => Ui.Realm.Rivals.Grows(Board, p)); // die anderen warten auf etwas
        return left.Count switch
        {
            0 => null,
            1 when left[0].Own => T($"Deine Region {left[0].Name} ist noch nicht fertig."),
            1 when !all && Ui.Part<BoardPlates>().HintOf(left[0]) is { } hint => T($"{left[0].Name}: {hint.text}."),
            1 => all ? T($"{left[0].Name} wächst noch.") : T($"{left[0].Name} ist noch nicht fertig."),
            2 => all ? T($"{left[0].Name} und {left[1].Name} wachsen noch.") : T($"{left[0].Name} und {left[1].Name} sind noch nicht fertig."),
            _ => all ? T($"{left.Count} Orte wachsen noch.") : T($"{left.Count} Orte sind noch nicht fertig."),
        };
    }

    string Market()
    {
        var r = Ui.Realm.Rivals;
        bool friends = r.On(Board.Spec.Layer).Any(f => f.State is RivalState.Partner or RivalState.Owned);
        return friends ? T($"Du und deine Partner versorgen {r.AlliedPercent(Board)} %. Nötig sind {r.ExamPercent} % der Kunden.") : T($"Du versorgst {r.AlliedPercent(Board)} % der Kunden. Nötig sind {r.ExamPercent} %.");
    }

    /// <summary>Welche Leitung gerade fehlt und wie lange noch.</summary>
    string Outage()
    {
        if (Board.Broken is not { } l) return T("Gerade sind alle Leitungen da");
        string where = Board.PlaceAt(l.A) is { } a && Board.PlaceAt(l.B) is { } b ? T($"zwischen {a.Name} und {b.Name}") : (Board.PlaceAt(l.A) ?? Board.PlaceAt(l.B)) is { } p ? T($"nach {p.Name}", "Ort")
            : T($"bei {Board.Places.MinBy(o => Math.Min(Board.Map.Distance(l.A, o.Cell), Board.Map.Distance(l.B, o.Cell)))!.Name}");
        return T($"Leitung {where} ist ausgefallen, noch {Until(l.OutUntil, Board.Now)} s");
    }

    Layer? Next => Board.Spec.Layer < Layer.Planet ? Board.Spec.Layer + 1 : null;

    /// <summary>Geschafft: Der Streifen bietet die nächste Ebene an. Auf dem Planeten bleibt er noch einen Tag stehen, dann geht er still weg.</summary>
    Exam Done() => Next is { } up
        ? Ui.Realm.CanOpen(up) ? new(T($"{Board.Spec.Exam} geschafft"), up == Layer.Continent ? T("Das ganze Land hat Strom.") : T("Der ganze Kontinent hat Strom."), up == Layer.Continent ? T("Zum Kontinent") : T("Zum Planeten")) : new("")
        : Board.Now < Board.ExamStart + Board.ExamLength + World.DayTicks ? new(T("Die ganze Welt hat Strom"), BoardOpening.Beginning(Ui.Realm)) : new("");

    void Press()
    {
        if (_exam.Rivals) { Rivals?.Invoke(); return; } // es zählt, was auf dem Knopf steht
        if (Board.Exam == ExamState.Passed) { if (Next is { } up) Ui.Sim.Do(CommandType.RealmOpen, (int)up); }
        else Ui.Send(CommandType.BoardExam, 0);
        _exam = Look(); _wait = 0; _stale = true;
    }

    // ---- Bausteine ----

    readonly System.Collections.Generic.List<Button> _buttons = new();
    Button ExamButton(float high)
    {
        var b = Hud.MakeButton(new Vector2(0, high));
        b.Pressed += Press;
        _buttons.Add(b);
        return b;
    }

    /// <summary>Wie lange es schon dunkel war, mit Balken bis zu dem, was erlaubt ist.</summary>
    sealed partial class Darkness : Control
    {
        const float Most = 200;
        /// <summary>Wird bei großer Schrift kürzer, wenn die Überschrift daneben sonst hineinliefe.</summary>
        public float Long { get; private set; } = Most;
        readonly Label _text = BoardMoney.Word(18, true);
        int _dark = -1;
        public bool AtLeft { set => _text.HorizontalAlignment = value ? HorizontalAlignment.Left : HorizontalAlignment.Right; }
        public Darkness() { MouseFilter = MouseFilterEnum.Ignore; Size = new Vector2(Long, 36); _text.Size = new Vector2(Long, 0); _text.HorizontalAlignment = HorizontalAlignment.Right; AddChild(_text); }
        public void Set(int dark) { Visible = dark >= 0; if (dark == _dark) return; _dark = dark; _text.Text = T($"dunkel {dark} von {Board.ExamSlack} s"); QueueRedraw(); }
        /// <summary>Falsch, wenn nicht einmal die Wörter hinpassen.</summary>
        public bool Fit(float room)
        {
            float words = WideOf(_text.Text, 18, true), wide = MathF.Ceiling(Math.Clamp(room, words, Most) / 2) * 2;
            if (wide != Long) { Long = wide; _text.Size = new Vector2(wide, 0); QueueRedraw(); }
            return room >= words;
        }
        public override void _Draw()
        {
            DrawRect(new Rect2(0, 26, Long, 10), Groove);
            DrawRect(new Rect2(0, 26, MathF.Round(Long * Math.Clamp((float)_dark / Board.ExamSlack, 0, 1)), 10), Chart.Warning);
        }
    }

    static float WideOf(string s, int size, bool strong) => (strong ? UiTheme.SemiBold : UiTheme.Medium).GetStringSize(s, HorizontalAlignment.Left, -1, size).X;

    // ---- Klein ----

    readonly PanelContainer _small = new() { Visible = false };
    readonly Control _page = new() { MouseFilter = MouseFilterEnum.Ignore };
    readonly ColorRect _light = new() { Color = Colors.Transparent, MouseFilter = MouseFilterEnum.Ignore }, _rule = new() { Color = Rule, MouseFilter = MouseFilterEnum.Ignore };
    readonly ForecastGraph _graph = new(false);
    readonly Label _title = BoardMoney.Word(20, true), _text = BoardMoney.Word(18), _key = BoardMoney.Word(16);
    readonly Darkness _dark = new();
    Button _go = null!;

    void BuildSmall()
    {
        AddChild(_small);
        _small.AddChild(_page);
        _go = ExamButton(50);
        foreach (var c in new Control[] { _light, _graph, _rule, _title, _text, _key, _dark, _go }) _page.AddChild(c);
        _graph.Position = new Vector2(4, 0);
        _small.MouseExited += () => _light.Color = Colors.Transparent;
        _small.GuiInput += ev =>
        {
            bool on = ev is InputEventMouse m && m.Position.Y < Frame + High + 26; // der Streifen darunter ist kein Knopf
            _light.Color = on ? new("3b4853") : Colors.Transparent;
            if (on && ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) Toggle();
        };
    }

    /// <summary>Platz zwischen dem Geld und den Knöpfen rechts. Reicht er nicht, rückt der Kasten unter die Knöpfe.</summary>
    Rect2 Room()
    {
        const float full = Wide + 2 * Frame + 8, least = 440, most = 420;
        float left = BoardMoney.Edge + BoardMoney.Wide + Gap, right = Ui.Size.X - BoardMoney.Edge, top = BoardMoney.Edge;
        foreach (var r in Ui.Others())
        {
            if (r.Position.Y > 160 || r.Position.X < left) continue;
            if (r.Position.X - Gap - left >= least) right = Math.Min(right, r.Position.X - Gap); else top = Math.Max(top, r.End.Y + Gap);
        }
        float wide = MathF.Floor(Math.Min(full, right - left) / 2) * 2;
        return new Rect2(Math.Clamp(right - wide, left, most), top, wide, 0);
    }

    void PlaceSmall()
    {
        var room = Room();
        _key.Visible = _light.Color.A > 0;
        if (_keys != Settings.Version) (_keys, _stale) = (Settings.Version, true);
        if (!_stale && _small.Position == room.Position && _small.Size.X == room.Size.X) return;
        _stale = false;
        float wide = room.Size.X - 2 * Frame - 8, y = High + 22;
        if (_day != null) _graph.Show(_day, wide, High);
        _key.Text = $"[{Settings.Label(Act.Forecast)}]";
        _key.Position = new Vector2(4 + wide - WideOf(_key.Text, 16, false), High + 1);
        (_light.Position, _light.Size) = (new Vector2(-4, -4), new Vector2(wide + 16, High + 29));
        var e = _exam;
        bool on = e.Title != "", button = e.Button != "", beside = on && !button && e.Dark < 0 && WideOf(e.Title, 20, true) + 20 + WideOf(e.Text, 18, false) <= wide - 6;
        _rule.Visible = _title.Visible = on;
        _text.Visible = on && e.Text != "";
        _go.Visible = button;
        _dark.Set(on ? e.Dark : -1);
        if (on)
        {
            (_rule.Position, _rule.Size) = (new Vector2(4, y + 5), new Vector2(wide, 2));
            float top = y + 14, side = 0, below = 0; // below: so weit rutscht die Dunkelzeit unter eine lange Überschrift
            _title.Text = e.Title; _text.Text = e.Text;
            if (button)
            {
                (_go.Text, _go.Disabled) = (e.Button, !e.Ready);
                _go.Size = new Vector2(WideOf(e.Button, 18, true) + 54, 50);
                side = _go.Size.X + 20;
            }
            if (e.Dark >= 0)
            {
                if (!_dark.Fit(wide - WideOf(e.Title, 20, true) - 24)) { below = 32; _dark.Fit(wide); _dark.AtLeft = true; } else _dark.AtLeft = false;
                side = _dark.Long + 20;
            }
            _title.Position = new Vector2(6, top);
            float high;
            if (beside) { _text.AutowrapMode = TextServer.AutowrapMode.Off; _text.Size = Vector2.Zero; _text.Position = new Vector2(wide + 2 - WideOf(e.Text, 18, false), top + 2); high = 28; }
            else if (e.Dark >= 0 && e.Text != "") { high = Lay(e.Text, wide - 4, top + 34 + below) + 36 + below; } // was ausgefallen ist, braucht die ganze Breite
            else high = 26 + (e.Text == "" ? 12 : Lay(Apart(e.Text, wide - 4 - side), wide - 4 - side, top + 25));
            high = Math.Max(high, button ? 58 : below > 0 ? 38 + below : 0);
            _go.Position = new Vector2(4 + wide - 2 - _go.Size.X, MathF.Round(top + (high - 50) / 2) - 2);
            _dark.Position = new Vector2(below > 0 ? 6 : 4 + wide - 2 - _dark.Long, top - 4 + below);
            y = top + high;
        }
        _page.CustomMinimumSize = new Vector2(wide + 8, y);
        _small.Position = room.Position;
        _small.Size = _small.GetCombinedMinimumSize();
    }

    /// <summary>Jeder Satz auf eine eigene Zeile, wenn beide passen.</summary>
    static string Apart(string text, float wide) => text.Split(". ") is [var a, var b] && WideOf(a + ".", 18, false) <= wide && WideOf(b, 18, false) <= wide ? $"{a}.\n{b}" : text;

    /// <summary>Legt den Text mit Umbruch hin und gibt zurück, wie hoch er wird.</summary>
    float Lay(string text, float wide, float y)
    {
        int lines = Math.Max(1, (int)MathF.Round(UiTheme.Medium.GetMultilineStringSize(text, HorizontalAlignment.Left, wide, 18).Y / UiTheme.Medium.GetHeight(18)));
        _text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _text.Text = text;
        (_text.Position, _text.Size) = (new Vector2(6, y), new Vector2(wide, lines * 23));
        return lines * 23;
    }

    // ---- Groß ----

    readonly PanelContainer _big = new() { Visible = false };
    readonly Control _sheet = new() { MouseFilter = MouseFilterEnum.Ignore };
    readonly ForecastGraph _wideGraph = new(true);
    readonly Label _head = BoardMoney.Word(24, true), _says = BoardMoney.Word(20, true);
    readonly Darkness _bigDark = new();
    readonly Control _table = new() { MouseFilter = MouseFilterEnum.Ignore };
    readonly Label[] _columns = new Label[3], _notes = new Label[4], _cells = new Label[12];
    readonly ColorRect[] _lines = new ColorRect[4];
    static readonly TextList RowNames = ["Bedarf", "Jederzeit", "Wind und Sonne", "Speicher"];
    Button _bigGo = null!, _close = null!;

    void BuildBig()
    {
        AddChild(_big);
        _big.AddChild(_sheet);
        _bigGo = ExamButton(44);
        _close = Hud.MakeButton(new Vector2(44, 44));
        _close.Icon = UiTheme.Picture("zeichen_schliessen");
        _close.IconAlignment = HorizontalAlignment.Center;
        _close.Pressed += () => Back();
        foreach (var c in new Control[] { _head, _says, _bigDark, _bigGo, _close, _wideGraph, _table }) _sheet.AddChild(c);
        _head.Position = new Vector2(4, 8);
        _wideGraph.Position = new Vector2(16, 58);
        _big.GuiInput += ev => { if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) Back(); };
        for (int i = 0; i < 3; i++) { _table.AddChild(_columns[i] = BoardMoney.Word(16)); _columns[i].HorizontalAlignment = HorizontalAlignment.Right; }
        Color[] colors = [UiTheme.Text, ForecastGraph.Steady, ForecastGraph.Weather, ForecastGraph.Store];
        for (int r = 0; r < 4; r++)
        {
            _table.AddChild(_lines[r] = new ColorRect { Color = new("333c46"), MouseFilter = MouseFilterEnum.Ignore });
            _lines[r].AddChild(new ColorRect { Color = colors[r], Position = new Vector2(0, 14), Size = new Vector2(14, 14), MouseFilter = MouseFilterEnum.Ignore });
            var name = BoardMoney.Word(20, false, UiTheme.Text);
            (name.Text, name.Position) = (RowNames[r], new Vector2(26, 8));
            _lines[r].AddChild(name);
            _lines[r].AddChild(_notes[r] = BoardMoney.Word(18));
            _notes[r].Position = new Vector2(26 + WideOf(RowNames[r], 20, false) + 14, 10);
            for (int c = 0; c < 3; c++) { var cell = _cells[r * 3 + c] = BoardMoney.Word(20, true); cell.HorizontalAlignment = HorizontalAlignment.Right; _lines[r].AddChild(cell); }
        }
    }

    void PlaceBig()
    {
        float wide = MathF.Floor(Math.Min(1128, Ui.Size.X - 224) / 2) * 2, top = 162, room = Ui.Size.Y - top - BarRoom;
        if (!_stale && _big.Size.X == wide && _roomWas == room) return;
        (_stale, _roomWas) = (false, room);
        if (_day == null) return;
        float inner = wide - 2 * Frame - 32, row = room < 560 ? 32 : 38;
        bool table = room > 400; // auf sehr kleinen Fenstern bleibt nur der Graph
        float rest = 36 + 58 + 30 + (table ? 32 + 4 * row : 4), high = MathF.Floor(Math.Clamp(room - rest, 120, 300) / 2) * 2;

        var e = _exam; var b = Board;
        bool button = e.Button != "" && e.Ready && !Few && b.Exam != ExamState.Passed; // warum er aus ist, sagt nur der Streifen
        float right = inner + 32 - 4;
        _close.Position = new Vector2(right - 44, 0); right -= 60;
        _bigGo.Visible = button;
        if (button) { (_bigGo.Text, _bigGo.Disabled) = (e.Button, !e.Ready); _bigGo.Size = new Vector2(WideOf(e.Button, 18, true) + 40, 44); right -= _bigGo.Size.X; _bigGo.Position = new Vector2(right, 0); right -= 20; }
        _bigDark.Set(e.Dark);
        if (e.Dark >= 0) { right -= _bigDark.Long; _bigDark.Position = new Vector2(right, 2); right -= 20; }
        _head.Text = _try ? T("So sähe es aus") : e.State is ExamState.Coming or ExamState.Running or ExamState.Failed ? e.Title : T("Nächster Tag");
        bool outage = b.Broken != null, short_ = _day.Worst >= 0 || _day.Stuck > 0;
        _says.AddThemeColorOverride("font_color", short_ && !outage ? Chart.Warning : UiTheme.Text);
        _says.Position = new Vector2(_head.Position.X + WideOf(_head.Text, 24, true) + 24, 11);
        float left = Math.Max(0, right - _says.Position.X);
        _says.Text = outage ? T($"Eine Leitung ist ausgefallen, noch {Until(b.Broken!.OutUntil, b.Now)} s") : WideOf(_day.Sentence, 20, true) <= left ? _day.Sentence : _day.Brief;
        _says.ClipText = true; _says.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _says.Size = new Vector2(left, 0);

        _wideGraph.Show(_day, inner, high);
        _table.Visible = table;
        _table.Position = new Vector2(16, 58 + high + 30);
        if (table) Fill(inner, row);
        _sheet.CustomMinimumSize = new Vector2(wide - 2 * Frame, rest - 36 + high);
        _big.Position = new Vector2(MathF.Round((Ui.Size.X - wide) / 2), top);
        _big.Size = _big.GetCombinedMinimumSize();
    }
    float _roomWas;

    void Fill(float wide, float row)
    {
        const float cell = 142;
        var day = _day!; var b = Board;
        ForecastDay.Point[] at = [day.At[0], day.Evening, day.Night];
        string[] heads = b.Spec.Layer == Layer.Planet ? [T("jetzt"), T("abends bei dir"), T("nachts bei dir")] : [T("jetzt"), T("am Abend"), T("nachts")];
        for (int c = 0; c < 3; c++)
        {
            float x = wide - cell * (3 - c);
            _columns[c].Text = heads[c];
            (_columns[c].Position, _columns[c].Size) = (new Vector2(x, 6), new Vector2(cell, 0));
            int[] mw = [at[c].Demand, at[c].CanSteady, at[c].CanWeather, at[c].Store];
            for (int r = 0; r < 4; r++) { var l = _cells[r * 3 + c]; l.Text = BoardText.Mw(mw[r]); (l.Position, l.Size) = (new Vector2(x, row / 2 - 11), new Vector2(cell, 0)); }
        }
        var stores = b.Stations.Where(s => s.Spec.IsStore).ToList();
        long roomy = stores.Sum(b.StoreRoom);
        _notes[1].Text = Names(b, false); _notes[2].Text = Names(b, true);
        _notes[3].Text = stores.Count == 0 ? T("noch keiner gebaut") : T($"{stores.Count} gebaut, {(roomy == 0 ? 0 : stores.Sum(s => s.Stock) * 100 / roomy)} % voll");
        for (int r = 0; r < 4; r++) (_lines[r].Position, _lines[r].Size) = (new Vector2(0, 32 + r * row), new Vector2(wide, 2));
    }

    static readonly (StationKind kind, string name)[] Short =
    [
        (StationKind.Coal, "Kohle"), (StationKind.Gas, "Gas"), (StationKind.Oil, "Öl"), (StationKind.Nuclear, "Atom"), (StationKind.Fusion, "Fusion"), (StationKind.Hydro, "Wasser"),
        (StationKind.Geo, "Erdwärme"), (StationKind.Waste, "Müll"), (StationKind.Algae, "Algen"), (StationKind.Ocean, "Meereswärme"),
        (StationKind.Tide, "Gezeiten"), (StationKind.Updraft, "Aufwind"), (StationKind.Kite, "Drachen"), (StationKind.Lightning, "Blitze"), (StationKind.Aurora, "Polarlicht"), (StationKind.Receiver, "Satelliten"),
    ];

    /// <summary>Woraus dieser Teil besteht, das Größte zuerst.</summary>
    static string Names(Board b, bool weather)
    {
        const int most = 4;
        var all = Short.Where(s => s.kind.Spec().Merit == Merit.Weather == weather).Select(s => (name: T(s.name), mw: b.Stations.Where(o => o.Kind == s.kind).Sum(o => (long)b.MeanMw(o)), any: b.Stations.Any(o => o.Kind == s.kind))).Where(s => s.any).Select(s => (s.name, s.mw)).ToList();
        if (weather) return all.Count == 0 ? T("wie das Wetter wird") : T("auch ") + List(all.OrderByDescending(s => s.mw).Select(s => s.name).ToArray());
        if (b.Places.Sum(p => (long)b.CopyMw(p)) is > 0 and var copies) all.Add((T("Baupläne"), copies));
        if (b.Places.Where(p => p.Own).Sum(p => (long)p.OfferMw) is > 0 and var own) all.Add((BoardText.Home(b.Spec.Layer), own));
        return List(all.OrderByDescending(s => s.mw).Select(s => s.name).ToArray());
        static string List(string[] n) => n.Length <= most ? string.Join(", ", n) : string.Join(", ", n.Take(most)) + T(" und mehr");
    }
}
