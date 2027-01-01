using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

/// <summary>Kasten oben links mit Geld und Strom.</summary>
public partial class BoardMoney : BoardPart
{
    /// <summary>Klick auf Geld oder Strom, soll die Übersicht im passenden Reiter öffnen. Ohne ist der Kasten nur zum Lesen da.</summary>
    public Action<Overview.Page>? Open;

    /// <summary>Lage des Kastens. Rechts daneben fängt die Vorschau an.</summary>
    public const float Edge = 14, Wide = 330;
    const float Inner = Wide - 32, Pad = 6, PowerAt = 66;
    static readonly Color Copper = new("c47c50"), Groove = new("14181d");

    readonly PanelContainer _box = new() { Position = new Vector2(Edge, Edge) };
    readonly Control _page = new();
    readonly Label _money = new() { ThemeTypeVariation = UiTheme.Money }, _income = Word(18), _what = Word(18), _mw = Word(18, true);
    readonly ColorRect _groove = new() { Color = Groove, MouseFilter = MouseFilterEnum.Ignore }, _bar = new() { Color = Copper, MouseFilter = MouseFilterEnum.Ignore };

    /// <summary>Ein Stück Text. Kräftig sind Zahlen und Namen, sonst ist es gedämpft.</summary>
    internal static Label Word(int size, bool strong = false, Color? color = null)
    {
        var l = new Label();
        l.AddThemeFontOverride("font", strong ? UiTheme.SemiBold : UiTheme.Medium);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeConstantOverride("line_spacing", 1);
        l.AddThemeColorOverride("font_color", color ?? (strong ? UiTheme.Text : UiTheme.Muted));
        return l;
    }

    public BoardMoney()
    {
        AddChild(_box);
        _box.AddChild(_page);
        Field(Overview.Page.Money, 0, PowerAt - 1);
        Field(Overview.Page.Power, PowerAt, 41);
        foreach (var c in new Control[] { _money, _income, _what, _mw, _groove, _bar }) _page.AddChild(c);
        _money.Position = new Vector2(Pad, -2);
        _income.Position = new Vector2(Pad, 42);
        _what.Position = new Vector2(Pad, PowerAt + 3);
        _mw.HorizontalAlignment = HorizontalAlignment.Right;
        (_mw.Position, _mw.Size) = (new Vector2(Pad, PowerAt + 3), new Vector2(Inner - 2 * Pad, 0));
        (_groove.Position, _groove.Size) = (new Vector2(Pad, 96), new Vector2(Inner - 2 * Pad, 8));
        _bar.Position = _groove.Position;
    }

    /// <summary>Fläche, die unter der Maus heller wird, wie in der Fabrik.</summary>
    void Field(Overview.Page page, float y, float high)
    {
        var f = new ColorRect { Color = Colors.Transparent, Position = new Vector2(0, y), Size = new Vector2(Inner, high) };
        f.MouseEntered += () => { if (Open != null) f.Color = new("3b4853"); };
        f.MouseExited += () => f.Color = Colors.Transparent;
        f.GuiInput += ev => { if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) Open?.Invoke(page); };
        _page.AddChild(f);
    }

    static string Dollars(long d, long full) => Math.Abs(d) < full ? T($"{d:N0} $") : BoardText.Money(d);

    /// <summary>Was gerade mit Strom hereinkommt, aus Fabriken und von allen Ebenen, denn es ist überall dieselbe Kasse. Brennstoff ist schon abgezogen.</summary>
    static long IncomeOf(World w) => w.IncomePerMinute + w.Regions.IncomePerMinute + FromMaps(w);
    /// <summary>Der Teil davon, den Land, Kontinent, Planet und gekaufte Konkurrenten einbringen.</summary>
    internal static long FromMaps(World w) => w.Realm.Boards.Sum(b => b.IncomePerMinute)
        + w.Realm.Rivals.All.Where(r => r.State == RivalState.Owned).Sum(r => w.Realm.Rivals.RevenueOf(r) * RivalRules.Margin / 100);

    readonly Queue<long> _recent = new();
    long _asked;

    /// <summary>
    /// Mitte der letzten 25 Sekunden. Wächst ein Ort ein Level, zahlt er einmal für zwei Minuten, und ein Brett rechnet das für zehn Sekunden auf die Minute
    /// hoch, das wäre dann ein Vielfaches. Null, solange nach dem Laden noch nicht alle Bretter gemessen haben.
    /// </summary>
    long? Steady(World w)
    {
        if (Math.Abs(w.Tick - _asked) > 2 * World.TicksPerSecond) _recent.Clear();
        _asked = w.Tick;
        if (w.Realm.Boards.Any(b => b.SuppliedMw > 0 && b.IncomePerMinute == 0)) return null;
        _recent.Enqueue(IncomeOf(w));
        if (_recent.Count > 25) _recent.Dequeue();
        return _recent.Order().ElementAt(_recent.Count / 2);
    }

    public override void Refresh(double delta)
    {
        _money.Text = Dollars(Ui.Sim.Money, 1_000_000_000);
        if (!Ui.Fresh) return;
        long owed = Ui.Realm.Owed; // Brennstoff, für den die Kasse zu leer war, geht von den nächsten Einnahmen ab
        _income.Text = owed > 0 ? T($"noch {Dollars(owed, 10_000_000)} offen") : Steady(Ui.Sim) is { } income ? T($"{Dollars(income, 10_000_000)} pro Minute") : "";
        _income.AddThemeColorOverride("font_color", owed > 0 ? Chart.Warning : UiTheme.Muted);
        // Orte ohne Leitung zählen nicht mit, wie bei den Städten
        var towns = Board.Places.Where(p => p.Connected && !p.Own).ToList();
        bool any = towns.Count > 0;
        int need = towns.Sum(p => p.DemandMw), got = towns.Sum(p => Math.Min(p.SuppliedMw, p.DemandMw)), home = Board.Places[0].OfferMw;
        string who = BoardText.Home(Board.Spec.Layer);
        _what.Text = any ? T("Strom") : home > 0 ? T($"{who} gibt ab") : T($"{who} hat nichts übrig");
        _mw.Text = any ? BoardText.Mw(got, need) : home > 0 ? BoardText.Mw(home) : "";
        _groove.Visible = _bar.Visible = any;
        _bar.Size = new Vector2(MathF.Round(_groove.Size.X * (need == 0 ? 1 : Math.Min(1, (float)got / need))), 8);
        _page.CustomMinimumSize = new Vector2(Inner, any ? 106 : 94);
        _box.Size = _box.GetCombinedMinimumSize();
    }
}
