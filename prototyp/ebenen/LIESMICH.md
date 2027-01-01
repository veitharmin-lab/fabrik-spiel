# Versuch „Eine Welt“

Ein abgegrenzter Versuch zum Ebenenkonzept, kein Teil des Spiels: zwei Wärmespeicher in einem Land, mit einer einzigen Kamera stufenlos vom Land bis zur Pumpe.
Er liest und schreibt keine Spielstände von Kilowatt County. Fällt er weg, genügt es, diesen Ordner, `tools/ebenen-pruefung`, `sim/texte/en/ebenenprobe.txt` und `.github/workflows/ebenenprobe.yml` zu löschen. Der zweite Versuch in `prototyp/entwurf` benutzt aber Kamera, Landschaft und Bilder von hier.

## Was er zeigen soll

- Ein Objekt jeder Ebene besteht aus Teilen der Ebene darunter: Speicher (Land) → Speicherfeld, Ladestation, Wärmeübergabe (Region) → Erhitzer, Pumpe, Tank (Fabrik).
- Eine Pumpe in der Ladestation von Speicher 1 geht aus. Nur Speicher 1 lädt langsamer, die Ursache ist benannt, nach dem Einschalten ist die Spur weg.
- Hinschauen, Zoomen, Speichern und Laden ändern das Ergebnis nicht.

Testfrage an Veith: **War dir immer klar, wo du bist und warum Speicher 1 langsamer lädt?**

## Aufbau

| Ort | Aufgabe |
| --- | --- |
| `kern/Plan.cs`, `kern/PlanBook.cs` | Baupläne: unveränderlich, mit Fassung, einmal für alle Anlagen. Regel `Chain` (das kleinste zählt) oder `Sum` (zusammenzählen) |
| `kern/Facility.cs` | Eine Anlage: feste Nummer, Abweichungen vom Plan, Inhalt. `Ability` ist, was sie gerade kann, `Cause` das Teil, das bremst |
| `kern/LevelWorld.cs` | Befehle und eine Rechnung je Sekunde. Kennt keine Kamera |
| `kern/Inside.cs` | Klappt das Innere zum Anzeigen auf, liest nur |
| `kern/LevelSave.cs` | Eigener Spielstand des Versuchs, samt Blick |
| `Ebenenprobe.cs`, `LevelCamera.cs` | Hauptszene, Auswahl, eine stufenlose Kamera |
| `Scenery.cs`, `FacilityView.cs`, `boden.gdshader` | Landschaft und Anlagen, auf jeder Zoomstufe dieselben Orte |
| `Overlay.cs`, `LevelUi.cs`, `Steps.cs` | Beschriftung, Tafeln, Testauftrag |
| `ProbeScript.cs` | Selbsttest und Bilder |

Der Rechenkern kommt ohne Godot aus. `bilder/malen.py` zeichnet die Maschinen neu.

## Starten und prüfen

```
godot --path . res://prototyp/ebenen/ebenen.tscn                                   im Repository starten
godot --path . res://prototyp/ebenen/ebenen.tscn -- --pruefen --sprache=de         Selbsttest mit Maus und Rad, auch en
godot --path . res://prototyp/ebenen/ebenen.tscn -- --bilder=ORDNER                Bilder aller Zoomstufen
dotnet run -c Release --project tools/ebenen-pruefung                              Rechenkern prüfen
dotnet run -c Release --project tools/ebenen-pruefung -- messen [STAND]            Laufzeit und Speicher messen
prototyp/ebenen/bauen.sh                                                           Programme für Windows und Linux, nach bin/ebenenprobe
```

GitHub baut beide Programme bei jeder Änderung hier und spielt sie unter Windows und Linux in beiden Sprachen durch. Veröffentlicht wird nichts.

## Grenzen

- Nur das Land und darunter ist spielbar. Kontinent und Planet gibt es als Bauplan, um Laufzeit zu messen.
- **Mehrere Vorräte unter einem Werk sind noch falsch verdichtet.** Ein Werk des Kontinents besteht aus acht Landwerken, führt aber einen gemeinsamen Inhalt. Fehlt in einem Landteil die Ladestation, wird es trotzdem ganz voll: 14,3 % zu viel (`tools/ebenen-pruefung` druckt die Zahl). Im Land auf Stufe 1 gibt es das Problem nicht.
- Verdichtet und einzeln gerechnet stimmen nur überein, wenn alle Teile an gemeinsamen Sammelleitungen hängen. So ist der Speicher auch gezeichnet.
- Kein Leitungsverlust, keine Konkurrenten, keine Forschung, ein einziger Ort je Netz.
