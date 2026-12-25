using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Fabrik;

// Über der Region übernimmt die Bedienung der Karte (BoardUi). Vom Hud bleiben nur die Knöpfe oben rechts und die großen Fenster.
public partial class Hud
{
    /// <summary>Hat man Land, Kontinent oder Planet vor sich? Setzt Main.</summary>
    internal bool OnMap;
    /// <summary>Wie deutlich die Werte der Fabrik noch zu sehen sind, 1 = ganz. Auf dem Weg zur Karte verblassen sie. Setzt Main.</summary>
    internal float FactoryShare = 1;

    /// <summary>Blendet alles aus, was nur zur Fabrik gehört. Wahr, wenn es dabei bleibt.</summary>
    bool HideForMap()
    {
        _openUpgrades.Visible = !OnMap;
        ShowWord();
        if (!OnMap) return false;
        foreach (var c in new Control[] { _infoPanel, _toolBar, _tip, _detail, _upgradePanel, _catalog }) c.Visible = false;
        (_upgradesOpen, _catalogOpen) = (false, false);
        Detail = null;
        _corner.Modulate = _contracts.Visible || _research.Visible || _regions.Visible ? Colors.Transparent : Colors.White;
        return true;
    }

    // ---- Kurze Meldung ----

    PanelContainer? _wordBox;
    Label _word = null!;
    string _said = "";
    bool _vital; // steht länger da und auch über offenen Fenstern
    ulong _saidUntil;

    /// <summary>Kurze Meldung oben in der Mitte, etwa nach dem Speichern auf der Karte. In der Fabrik steht so etwas an der Maus, nur Wichtiges auch hier.</summary>
    internal void Say(string text, bool vital = false) => (_said, _vital, _saidUntil) = (text, vital, Time.GetTicksMsec() + (vital ? 8_000u : 2_000u));

    void ShowWord()
    {
        bool said = Time.GetTicksMsec() < _saidUntil;
        string text = said ? _said : OnMap && Main.Paused ? "PAUSE" : "";
        bool shown = text != "" && (!WindowOpen || said && _vital);
        if (_wordBox == null)
        {
            if (!shown) return;
            _root.AddChild(_wordBox = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore });
            _wordBox.AddChild(_word = new Label { HorizontalAlignment = HorizontalAlignment.Center });
        }
        _wordBox.Visible = shown;
        if (!shown) return;
        if (_word.Text != text) { _word.Text = text; _wordBox.Size = Vector2.Zero; }
        float top = !OnMap ? 0 : Main.BoardUi?.Part<BoardForecast>().Panels.Select(r => r.End.Y).DefaultIfEmpty(0).Max() ?? 0;
        _wordBox.Position = new Vector2((_root.Size.X - _wordBox.Size.X) / 2, top + 12).Round();
    }

    /// <summary>Kästen, die über der Karte liegen, für BoardUi.Others.</summary>
    internal IEnumerable<Rect2> OverMap => _root.GetChildren().OfType<PanelContainer>().Where(p => p.Visible && p.Modulate.A > 0).Select(p => p.GetRect());
    /// <summary>Verdeckt ein großes Fenster die ganze Karte?</summary>
    internal bool WindowOpen => _menu.Visible || _contracts.Visible || _research.Visible || _overview.Visible || _regions.Visible;
}
