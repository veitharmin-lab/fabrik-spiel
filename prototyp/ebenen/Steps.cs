using System;
using System.Collections.Generic;
using System.Linq;

namespace Fabrik.Ebenen;

/// <summary>Die Testschritte auf der Karte links. Sie haken sich selbst ab, in jeder Reihenfolge, die Sinn ergibt.</summary>
public sealed class Steps
{
    public readonly bool[] Done = new bool[5];
    public ulong Saved;
    public bool Loaded;
    bool _broken;

    public static IEnumerable<string> Texts() =>
    [
        T("Zoome mit dem Mausrad auf Speicher 1, bis du Maschinen siehst."),
        T("Schalte in der Ladestation eine Pumpe aus."),
        T("Zoome hinaus bis zum Land. Was hat sich an Speicher 1 geändert, was an Speicher 2?"),
        T("Finde zurück zur Ursache und schalte die Pumpe wieder ein."),
        T("Speichere, schau woanders hin und lade. Bist du wieder dort, wo du warst?"),
    ];
    public static string Question() => T("Testfrage: War dir immer klar, wo du bist und warum Speicher 1 langsamer lädt?");

    internal void Look(Ebenenprobe p)
    {
        if (p.World.Find(1) is not { } first) return;
        bool off = first.Ability.Charge < first.Plan.Own.Charge;
        if (!Done[0] && p.Cam.Level == Level.Factory && p.StoreOf(1)!.Visible) Done[0] = true;
        if (!Done[1] && off) Done[1] = true;
        if (off && p.Cam.Level == Level.Country) _broken = true;
        if (!Done[2] && Done[1] && _broken) Done[2] = true;
        if (!Done[3] && Done[1] && !off) Done[3] = true;
        if (!Done[4] && Saved != 0 && Loaded) Done[4] = true;
    }

    public void Reset() { Array.Clear(Done); (Saved, Loaded, _broken) = (0, false, false); }
}
