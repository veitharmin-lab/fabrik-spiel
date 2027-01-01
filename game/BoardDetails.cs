using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>
/// Tafel rechts mit allen Werten zum Angeklickten und den Knöpfen dazu, und beim Draufzeigen eine kurze Karte an der Maus.
/// Was in der Tafel steht, sammeln BoardDetails.Place.cs und BoardDetails.Station.cs, hier steht nur, wie sie sich hinlegt.
/// </summary>
public partial class BoardDetails : BoardPart
{
    /// <summary>Wer vor der Reise in eine andere Region noch etwas zeigen will, hängt sich hier ein. Ohne: gleich hinfahren.</summary>
    public Action<int>? Travel;
    /// <summary>Öffnet das Forschungsfenster.</summary>
    public Action? Research;

    const float Right = 12, Top = 108, Low = 120; // Low: so viel bleibt unten für die Bauleiste frei
    readonly TipCard _tip = new() { Visible = false };
    readonly DetailPanel _panel;
    readonly List<DetailPanel.Row> _rows = new();
    object? _shown;
    Vector2 _room; // Oberkante und Höhe
    bool _again;   // nach einem Klick gleich neu füllen
    int Tight { get => _panel.Tight; set => _panel.Tight = value; }

    public BoardDetails() => _panel = new DetailPanel { Closed = () => Ui.Select(null), Visible = false };
    public override void _Ready() { AddChild(_panel); AddChild(_tip); }

    public override IEnumerable<Rect2> Panels => _panel.Visible ? [_panel.GetRect()] : [];
    /// <summary>Für die Schilder: Die Tafel ist nur kurz offen.</summary>
    internal void AddTo(List<Rect2> over) { if (_panel.Visible) over.Add(_panel.GetRect()); }

    public override void Refresh(double delta)
    {
        ShowTip();
        var what = Ui.Selected;
        if (what != _shown) { Crowded = false; _sure.Drop(); _asks = false; } // wer etwas anderes ansieht, hat nicht Ja gesagt
        var room = Room();
        if (what != null && room.Y <= 0 && !Crowded) { Crowded = true; room = Room(); }
        _panel.Visible = what != null && room.Y > 0;
        if (!_panel.Visible) { (_shown, Crowded) = (null, false); return; }
        bool other = what != _shown || room != _room;
        if (_asks && !_sure.Asks(what)) _again = true; // zu lange überlegt
        if (!other && !_again && !Ui.Fresh || !other && _panel.Held) return;
        if (other) Tight = 0;
        (_shown, _room, _again) = (what, room, false);
        // Passt es nicht, wird es enger gesetzt und bleibt dann so
        for (; ; Tight++)
        {
            Fill(what!);
            _panel.Show(_rows);
            _panel.Size = _panel.GetCombinedMinimumSize();
            if (_panel.Size.Y <= room.Y) break;
            if (Tight < 2) continue;
            if (Crowded) break;
            // Bei großer Schrift reicht der Platz sonst nicht: Dann macht die kleine Vorschau solange Platz
            Crowded = true;
            _room = room = Room();
            Tight = -1;
        }
        // Reicht auch das nicht (150 % auf einem niedrigen Fenster), wird sie im Ganzen etwas kleiner, statt auf der Leiste zu liegen
        _panel.Scale = Vector2.One * Math.Clamp(room.Y / _panel.Size.Y, 0.65f, 1);
        _panel.Position = new Vector2(Size.X - _panel.Size.X * _panel.Scale.X - Right, room.X);
    }

    /// <summary>Die Tafel braucht den Platz der kleinen Vorschau.</summary>
    internal bool Crowded { get; private set; }

    /// <summary>Oberkante und Höhe des freien Streifens am rechten Rand. Ein großes Fenster darüber lässt keinen Platz.</summary>
    Vector2 Room()
    {
        float top = Top, end = Size.Y - Low, left = Size.X - Right - 440;
        var ahead = Ui.Part<BoardForecast>().Panels.ToList(); // liegt bei großer Schrift unter den Knöpfen rechts oben, also tiefer als die anderen
        foreach (var r in Crowded ? Ui.Panels.Except(ahead) : Ui.Panels)
        {
            if (r.End.X <= left || _panel.Visible && r == _panel.GetRect()) continue;
            if (r.Position.Y < 60 || ahead.Contains(r)) top = Math.Max(top, r.End.Y + 8);
            else if (r.End.Y > Size.Y - 60) end = Math.Min(end, r.Position.Y - 8);
            else return Vector2.Zero;
        }
        return new Vector2(top, end - top);
    }

    // ---- Draufzeigen ----

    Vector2 _tipMouse; object? _pointed, _tipSelected;

    void ShowTip()
    {
        if (Ui.Tool != BoardTool.None || Ui.Covers(Ui.Mouse)) { _tip.Visible = false; _pointed = null; return; }
        if (Ui.Mouse != _tipMouse || Ui.Selected != _tipSelected || Ui.Fresh)
        {
            (_tipMouse, _tipSelected) = (Ui.Mouse, Ui.Selected);
            _pointed = Ui.Part<BoardPlates>().At(Ui.Mouse / BoardUi.Unit) != null ? null : (object?)Board.StationAt(Ui.Hover) ?? (Board.PlaceAt(Ui.Hover) == null ? (object?)Ui.Map.LineAt(Ui.Mouse) ?? (Ui.Hover < 0 ? null : Board.Map.FieldOn(Ui.Hover)) : null);
            _tip.Show(_pointed == Ui.Selected ? default : _pointed switch { Station s => TipFor(s), Line l => TipFor(l), Field f => new(NameOf(f.Kind)), _ => default });
        }
        if (!_tip.Visible) return;
        _tip.Size = _tip.GetCombinedMinimumSize();
        var mouse = Ui.Mouse / BoardUi.Unit; var at = mouse + new Vector2(20, 16);
        if (at.X > Size.X - _tip.Size.X) at.X = mouse.X - 12 - _tip.Size.X;
        _tip.Position = at.Clamp(Vector2.Zero, (Size - _tip.Size).Max(Vector2.Zero)).Round();
    }

    static string NameOf(Deposit d) => d switch { Deposit.Gas => T("Gas"), Deposit.Oil => T("Öl"), Deposit.Heat => T("Erdwärme"), _ => T("Kohle") };

    // ---- Zeilen ----

    void Fill(object what)
    {
        _rows.Clear(); _asks = false;
        switch (what) { case Place p: Fill(p); break; case Station s: Fill(s); break; case Line l: Fill(l); break; }
    }

    void Head(string icon, string name, string sub, Texture2D? picture = null) => _rows.Add(new(DetailPanel.Kind.Head, name, sub, Icon: icon, Picture: picture ?? PictureOf(icon)));
    /// <summary>Trennstrich, aber nie zwei hintereinander.</summary>
    void Rule() { if (_rows[^1].Kind != DetailPanel.Kind.Line) _rows.Add(new(DetailPanel.Kind.Line)); }
    void Pair(string word, string value) => _rows.Add(new(DetailPanel.Kind.Pair, word, value));
    void Note(string text, bool warn = false) => _rows.Add(new(DetailPanel.Kind.Note, "", text, warn));
    void Text(string text) => _rows.Add(new(DetailPanel.Kind.Text, "", text));
    void Bar(double value, double most, double mark = -1) => _rows.Add(new(DetailPanel.Kind.Bar, "", "", true, value / Math.Max(1, most), mark < 0 ? -1 : mark / Math.Max(1, most)));

    /// <summary>
    /// Etwas, das man kaufen kann: Überschrift, was es bringt, Knopf mit Preis. Geht es nicht, ist der Knopf aus und rechts neben der Überschrift steht warum.
    /// Sonst steht dort, wie viel vom Preis schon als Teile im Lager der Firma liegt.
    /// </summary>
    void Offer(string id, string title, string effect, string action, PartBill bill, string? why, Action press)
    {
        why ??= bill.Cash > Ui.Sim.Money ? T($"es fehlen {BoardText.Money(bill.Cash - Ui.Sim.Money)}") : null;
        _rows.Add(new(DetailPanel.Kind.Offer, title, why ?? (bill.Percent > 0 ? T($"{bill.Percent} % aus dem Lager") : "")));
        if (effect != "" && Tight < 2) Text(effect);
        Price(id, action, bill.Cash > 0 ? BoardText.Money(bill.Cash) : T("kostet nichts"), why == null ? press : null);
    }
    void Price(string id, string action, string price, Action? press) => _rows.Add(new(DetailPanel.Kind.Price, action, price, Icon: id, Press: press == null ? null : () => { press(); _again = true; }));

    readonly BoardSure _sure = new(); bool _asks;
    /// <summary>Der Knopf zum Abreißen fragt erst nach, und dann steht rechts, was alles mitgeht.</summary>
    void Demolish(object what, string brings, string goesToo, Action remove)
    {
        _asks = _sure.Asks(what);
        string ask = goesToo.Length > 18 ? T("Wirklich?") : T("Wirklich abreißen?"); // beides steht auf einem Knopf
        Price("abriss", _asks ? ask : T("Abreißen"), _asks && goesToo != "" ? goesToo : brings, () => { if (_sure.Click(what)) remove(); });
    }

    static readonly Dictionary<string, ImageTexture> Pictures = new();
    static ImageTexture PictureOf(string icon) => Pictures.TryGetValue(icon, out var t) ? t : Pictures[icon] = UiTheme.Picture(icon);

    static string Percent(double part) => part is > 0 and < 0.01 ? T("unter 1 %") : T($"{Math.Floor(part * 100):0} %");
    /// <summary>„reicht noch 3 min“, ab drei Stunden nur noch „sehr lange“.</summary>
    static string Lasts(double seconds) => seconds > 3 * 3600 ? T("sehr lange") : BoardText.Time(seconds);
}
