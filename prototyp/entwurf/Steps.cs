using System;
using System.Collections.Generic;
using System.Linq;
using Fabrik.Ebenen;

namespace Fabrik.Entwurf;

/// <summary>Die Testschritte auf der Karte links. Sie haken sich selbst ab.</summary>
public sealed class Steps
{
    public readonly bool[] Done = new bool[5];

    public static IEnumerable<string> Texts() =>
    [
        T("Zoome in Gelände 1 auf einen leeren Hof. Bau eine Ladestation: Erhitzer und Pumpen, mit Rohren bis zum Anschluss unten am Rand."),
        T("Bau auf zwei anderen Höfen ein Speicherfeld aus Tanks und eine Wärmeübergabe aus Dampfkesseln und Turbinen."),
        T("Zoome hinaus bis zum Land. Aus deinem Gelände ist ein Wärmespeicher geworden."),
        T("Setz deinen Speicher auf der Landkarte ein zweites Mal."),
        T("Bring beide Städte ohne Ausfall durch eine Nacht."),
    ];
    public static string Question() => T("Testfrage: Fühlt sich der Speicher auf der Landkarte wie dein eigener an, und was war unten zu viel Handarbeit?");

    internal void Look(Baustelle p)
    {
        var w = p.World; var ready = w.Plants.Where(e => e.Design.Own.Complete).ToList();
        Done[0] |= w.Plants.Any(e => Enumerable.Range(0, Site.Yards).Any(i => e.Site.YardAt(i)?.Own.Charge > 0));
        Done[1] |= ready.Count > 0;
        Done[2] |= ready.Count > 0 && p.Cam.Level == Level.Country;
        Done[3] |= ready.Count > 1;
        Done[4] |= w.QuietNights > 0;
    }
    public void Reset() => Array.Clear(Done);
}
