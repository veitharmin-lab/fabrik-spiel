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
        if (!OnMap) return false;
        foreach (var c in new Control[] { _infoPanel, _toolBar, _tip, _detail, _upgradePanel, _catalog }) c.Visible = false;
        (_upgradesOpen, _catalogOpen) = (false, false);
        Detail = null;
        _corner.Modulate = _contracts.Visible || _research.Visible || _regions.Visible ? Colors.Transparent : Colors.White;
        return true;
    }

    /// <summary>Kästen, die über der Karte liegen, für BoardUi.Others.</summary>
    internal IEnumerable<Rect2> OverMap => _root.GetChildren().OfType<PanelContainer>().Where(p => p.Visible && p.Modulate.A > 0).Select(p => p.GetRect());
    /// <summary>Verdeckt ein großes Fenster die ganze Karte?</summary>
    internal bool WindowOpen => _menu.Visible || _contracts.Visible || _research.Visible || _overview.Visible || _regions.Visible;
}
