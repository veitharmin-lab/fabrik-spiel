# Versuch „Eine Welt 2“

Der zweite abgegrenzte Versuch zum Ebenenkonzept, kein Teil des Spiels. Grundlage ist Veiths Wahl vom 1.1.2027, „Erst unten selbst bauen“: **Was man unten baut, wird oben zum Element.**
Er liest und schreibt keine Spielstände von Kilowatt County. Fällt er weg, genügt es, diesen Ordner, `tools/entwurf-pruefung`, `sim/texte/en/entwurf.txt` und `.github/workflows/entwurf.yml` zu löschen. Kamera, Landschaft und Bilder nimmt er aus dem ersten Versuch in `prototyp/ebenen`, der also bleiben muss.

## Die Regel

- Maschinen und Rohre (Fabrik) → Hof (Region) → Gelände mit sechs Höfen (Land) → Werk des Kontinents → Werk des Planeten. Ein Element besteht nur aus Elementen der Ebene direkt darunter, das prüft der Konstruktor von `Element`.
- Es gibt nichts Fertiges. Was irgendwo steht und etwas leistet, kann man auf seiner Ebene noch einmal setzen, ohne es extra zu speichern.
- Kopien sind eigenständig. Wer eine umbaut oder abschaltet, ändert die anderen nicht. „Umbauen wie Speicher 1“ kostet nur den Unterschied.
- Ein Hof zählt, was über Rohre oder Wand an Wand mit seinem Anschluss verbunden ist. Laden ist das Kleinere aus Erhitzern und Pumpen, Abgeben das Kleinere aus Dampfkesseln und Turbinen. Ein Gelände zählt seine Höfe zusammen, durch die Tanks passen je 100 MW.

Testfrage an Veith: **Fühlt sich der Speicher auf der Landkarte wie dein eigener an, und was war unten zu viel Handarbeit?**

## Aufbau

| Ort | Aufgabe |
| --- | --- |
| `kern/Element.cs`, `kern/Yard.cs` | Elemente aller Ebenen, unveränderlich, gleich gebaut heißt dasselbe Objekt. `Combine` ist die Regel, nach der aus Teilen ein Ganzes wird |
| `kern/Estate.cs` | Eine Anlage auf der Landkarte: Nummer, Element, was abgeschaltet ist, Inhalt. `Ability`, `Causes` |
| `kern/BuildWorld.cs` | Alle Befehle (`Deed`), warum etwas nicht geht (`Check`), eine Rechnung je Sekunde. Kennt keine Kamera |
| `kern/Inner.cs`, `kern/BuildSave.cs` | Anteile zum Anzeigen, Spielstand |
| `Baustelle.cs` | Hauptszene: Kamera, Auswahl, Werkzeug in der Hand (`Tool`), Vorschau (`Aim`) |
| `EstateView.cs` | Zeichnet, was gebaut ist, und die Vorschau |
| `BuildUi.cs`, `Names.cs`, `Steps.cs` | Werkzeuge je Ebene, Tafeln, Namen, Testauftrag |
| `BuildProbe.cs`, `Sample.cs` | Selbsttest mit Maus und Tasten, Beispielspeicher nur für Prüfungen und Bilder |

## Starten und prüfen

```
godot --path . res://prototyp/entwurf/entwurf.tscn                                 im Repository starten
godot --path . res://prototyp/entwurf/entwurf.tscn -- --pruefen --sprache=de       Selbsttest, auch en
godot --path . res://prototyp/entwurf/entwurf.tscn -- --bilder=ORDNER              Bilder vom Bauen bis zur Nacht
dotnet run -c Release --project tools/entwurf-pruefung                             Rechenkern prüfen
dotnet run -c Release --project tools/entwurf-pruefung -- messen                   Laufzeit und Speicher messen
prototyp/entwurf/bauen.sh                                                          Programme für Windows und Linux, nach bin/entwurf
```

GitHub baut beide Programme bei jeder Änderung hier und spielt sie unter Windows und Linux in beiden Sprachen durch. Veröffentlicht wird nichts.

## Grenzen

- Nur Wärmespeicher. Spielbar sind Fabrik, Region und Land, Kontinent und Planet werden nur gerechnet.
- Strom, Rohre und Leitungen verlieren nichts und haben keine Obergrenze, nur die Maschinen zählen.
- Preise und Startgeld (90.000 $) sind so gewählt, dass zwei Speicher in den ersten Tag passen. Sie sind kein Vorschlag für das Spiel.
- Ein Werk des Kontinents mit einem gemeinsamen Vorrat ist weiter offen, siehe `prototyp/ebenen/LIESMICH.md`.
