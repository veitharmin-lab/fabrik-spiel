using System.Linq;
using Fabrik.Sim;
using Godot;

namespace Fabrik;

// Wege ins Lexikon und zurück: Buchknopf an den Werten eines Gebäudes, auf den Katalogkarten und oben rechts, dazu eine Taste.
public partial class Hud
{
    LexiconWindow _lexicon = null!;
    Pane? _readFrom; // dieses Fenster geht beim Schließen wieder auf

    /// <summary>Schlägt einen Artikel auf. Schließen führt zurück zu dem Fenster, aus dem man kam.</summary>
    public void ReadAbout(Lexicon.Link link)
    {
        if (!_lexicon.Visible) _readFrom = _panes.Find(p => p.IsOpen() && p.Room != Room.Values && p.Box != _lexicon); // die Werte eines Gebäudes ruhen nur und kommen von selbst wieder
        _lexicon.Read(link);
    }

    /// <summary>Taste und Knopf: aufschlagen, womit man gerade zu tun hat, sonst der erste Artikel.</summary>
    public void ToggleLexicon()
    {
        if (_lexicon.Visible) { CloseLexicon(); return; }
        ReadAbout(Detail is { } e ? Lexicon.For(e) : Main.KindOf(Main.Tool) is { } kind ? kind : "staedte");
    }

    void CloseLexicon()
    {
        _lexicon.Visible = false;
        _readFrom?.Show(true);
        _readFrom = null;
    }

    // Nur für Prüfläufe
    internal string? ReadingOf => _lexicon.Current;
    internal Rect2 BookOnDetail => _detail.BookRect;
    internal Rect2 LexiconBack => _lexicon.BackRect;
    internal bool LexiconFits => _lexicon.PageFits;

    /// <summary>Das Buch auf einer Katalogkarte, links neben dem Stern, nur solange die Maus auf der Karte liegt.</summary>
    Button MakeBook(Button card, EntityKind kind)
    {
        var book = CornerSign(card, CardWidth - 76);
        book.Icon = UiTheme.Picture("zeichen_lexikon");
        book.Pressed += () => ReadAbout(kind);
        return book;
    }

    /// <summary>Ein Zeichen zum Anklicken oben auf einer Karte, ohne eigenen Rahmen.</summary>
    static Button CornerSign(Button card, float x)
    {
        var b = new Button { FocusMode = Control.FocusModeEnum.None, IconAlignment = HorizontalAlignment.Center, Position = new Vector2(x, 4), Size = new Vector2(34, 36) };
        foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" }) b.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        card.AddChild(b);
        return b;
    }
}
