using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Fabrik;

// Alle Fenster über Fabrik und Landkarte. Ein neues wird in BuildWindows mit einer Zeile angemeldet, mehr braucht es nicht, und niemand schließt ein anderes von Hand:
// Geht es auf, gehen die anderen zu. Esc schließt es. Klicks, Mausrad und die kurze Karte an der Maus enden davor. --playtest=fenster kennt es und verlangt, dass es dort geprüft wird.
public partial class Hud
{
    /// <summary>Wie viel Platz ein Fenster für sich nimmt, das größte zuletzt.</summary>
    enum Room
    {
        /// <summary>Steht neben der Fabrik, gespielt wird weiter. Über der Landkarte gibt es das nicht.</summary>
        Side,
        /// <summary>Die Werte eines Gebäudes: wie Side, ruhen aber unter einem großen Fenster und sind danach wieder da.</summary>
        Values,
        /// <summary>Groß, daneben ist noch etwas von der Welt zu sehen.</summary>
        Large,
        /// <summary>Deckt alles zu.</summary>
        Full,
    }

    /// <param name="Name">steht nie auf dem Bildschirm, nur in Prüfläufen, deshalb nicht übersetzt</param>
    /// <param name="IsOpen">ohne Angabe: ob der Kasten zu sehen ist</param>
    /// <param name="Show">ohne Angabe: den Kasten zeigen oder nicht</param>
    sealed record Pane(string Name, Control Box, Room Room, Func<bool> IsOpen, Action<bool> Show) { public bool Was; }
    readonly List<Pane> _panes = new();

    void AddWindow(string name, Control box, Room room, Func<bool>? isOpen = null, Action<bool>? show = null) =>
        _panes.Add(new(name, box, room, isOpen ?? (() => box.Visible), show ?? (on => box.Visible = on)));

    /// <summary>Hier steht jedes Fenster, das sich mit einem anderen in die Quere kommen kann. Das Menü nicht: Es hält das Spiel an und liegt über allem.</summary>
    void BuildWindows()
    {
        AddWindow("Baukatalog", _catalog, Room.Side, () => _catalogOpen, on => _catalogOpen = on);
        AddWindow("Upgrades", _upgradePanel, Room.Side, () => _upgradesOpen, on => _upgradesOpen = on);
        AddWindow("Anzeigen", _views, Room.Side);
        AddWindow("Verträge", _contracts, Room.Full);
        AddWindow("Forschung", _research, Room.Full);
        AddWindow("Übersicht", _overview, Room.Large);
        AddWindow("Regionen", _regions, Room.Full);
        AddWindow("Lexikon", _lexicon, Room.Large);
        AddWindow("Werte", _detail, Room.Values, () => Detail != null, on => { if (!on) ShowDetail(null); });
    }

    /// <summary>Nie zwei zugleich: Was seit dem letzten Bild aufging, bleibt, der Rest geht zu. Läuft vor allem anderen, damit man nie beide sieht.</summary>
    void KeepOne()
    {
        var fresh = _panes.LastOrDefault(p => !p.Was && p.IsOpen());
        foreach (var p in _panes)
        {
            bool rests = fresh != null && (p.Room == Room.Values && fresh.Room > Room.Values || fresh.Room == Room.Values && p.Room > Room.Values);
            if (fresh != null && p != fresh && !rests && p.IsOpen()) p.Show(false);
            p.Was = p.IsOpen();
        }
    }

    bool AnyOpen(Room atLeast) => _panes.Exists(p => p.Room >= atLeast && p.IsOpen());
    /// <summary>Ist ein großes Fenster offen? Das Menü zählt hier nicht.</summary>
    bool BigOpen => AnyOpen(Room.Large);
    /// <summary>Deckt ein Fenster das ganze Bild zu?</summary>
    internal bool FullOpen => AnyOpen(Room.Full);
    /// <summary>Verdeckt ein großes Fenster die Welt?</summary>
    internal bool WindowOpen => _menu.Visible || BigOpen;

    /// <summary>Ist von diesem Kasten noch alles zu sehen? Was nur halb hervorschaut, verschwindet so lange ganz und nimmt dann auch keinen Klick mehr.</summary>
    bool Clear(Control c) => !AnyOpen(Room.Full) && !_panes.Exists(p => p.Room == Room.Large && Behind(p.Box, c));

    public bool MenuOpen => _menu.Visible;
    public void OpenMenu() => _menu.Open();
    /// <summary>Schließt, was offen ist, das Menü zuerst, dann das größte. Wahr, wenn etwas offen war.</summary>
    public bool CloseWindow()
    {
        if (_menu.Visible) { _menu.Close(); return true; }
        if (_panes.Where(p => p.IsOpen()).MaxBy(p => p.Room) is not { } top) return false;
        if (top.Box == _lexicon) CloseLexicon(); else top.Show(false);
        return true;
    }

    /// <summary>Zu den Landkarten kommen nur die großen Fenster mit.</summary>
    void CloseSides() { foreach (var p in _panes) if (p.Room <= Room.Values) { p.Show(false); p.Box.Visible = false; } }

    // ---- Nur für Prüfläufe ----

    IEnumerable<(string name, Control box)> Windows => _panes.Select(p => (p.Name, p.Box)).Append(("Einstellungen", _menu));
    internal IEnumerable<string> WindowNames => Windows.Select(w => w.name);
    internal IEnumerable<string> OpenWindows => Windows.Where(w => w.box.Visible).Select(w => w.name);
    internal IEnumerable<Rect2> OpenRects => Windows.Where(w => w.box.Visible).Select(w => w.box.GetGlobalRect());
}
