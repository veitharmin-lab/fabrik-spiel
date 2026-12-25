# Splitter und Bandbrücke

Auftrag von Veith (25.12.): „splitter und eine möglichkeit förderbänder zu kreutzen.“
Fertig ist die Simulation mit Tests. Bilder und Bedienung fehlen noch, siehe unten.

## Regeln (fertig, `sim/Junctions.cs`)

- **Splitter** (`EntityKind` 41, 20 $, ein Feld): Eingang hinten, bis zu drei Ausgänge (geradeaus, rechts, links), reihum. Volle oder geschlossene Ausgänge überspringt er, das Band verliert nie Tempo. Zur Seite öffnet er nur, wenn dort etwas wegführt oder anfängt. Ein Band, das nur nebenher läuft, bekommt nichts. Wird ein Ausgang abgerissen, läuft seine Ware zur Mitte zurück und nimmt einen anderen.
- **Bandbrücke** (`EntityKind` 42, 10 $, ein Feld): zwei unabhängige Bahnen, Ost-West oben, Nord-Süd darunter. `Dir` sagt beide Richtungen, siehe `Crossing.WaysOf`, so dreht `R` und jeder Bauplan richtig. Die Richtung kommt von selbst aus den Bändern an den Enden (`World.AlignCrossings`), mehrere hintereinander zählen als eine.
- Beide dürfen auf ein liegendes oder geplantes Band gesetzt werden (Ware bleibt, Bandpreis zurück). Nochmal darüber dreht nur. Sie brauchen keinen Strom, Kabel und Rohre laufen darunter durch, man läuft darüber.
- Spielstand: freiwilliges Feld `Junctions`, gehört zur Region. Bänder, Bahnen und Splitter sind `Conveyor`, die Reihenfolge baut `World.OrderBelts`.
- Für die Grafik: `World.Hands` (gibt der Nachbar hier etwas hinein?), `World.Takes` (nimmt er es an?), `Splitter.IsOpen`, `Splitter.Turn`, `Crossing.Lane`, `World.ItemsOn`, `World.RateOf(SplitterLane)`.
- Tests: `Fabrik.Tests baender 60`. Dazu stehen beide in den Teilen zufall, logic, regionen und ganzes. Das Ausgabeverzeichnis muss im Repo liegen, sonst finden die Tests die alten Spielstände nicht.

## Noch zu bauen

1. **Bilder** in `game/pixel/baender/` (png, json, je `.import` mit `importer="keep"`), Quelle ist der Bausatz in `/mnt/project-files/pixelstil/quelle` und `/mnt/project-files/gueterbahnhof/quelle`. Feld 32 x 25 Bildpunkte, 8 Bilder je Bandlauf, Licht von vorn links, nie spiegeln.
   - Brücke: Deck für Ost und West mit Rampen, durchgehend, wenn daneben noch eine Brücke steht, Schatten, vorn sichtbare Tunnelöffnung. Die untere Bahn nutzt `band_N` und `band_S`.
   - Splitter: vier Eckblöcke aus Stahl, helle Backen am Eingang, in der Mitte ein Drehteller mit Rille, die zum Ausgang zeigt, halbe Bänder zu den offenen Seiten, geschlossene Seiten mit niedriger Klappe. Keine Pfeile darauf.
   - Symbole für die Leiste und Abrissbilder.
   - Zeichenfolge: Bänder und untere Bahnen, Ware darauf, Brückendecks, Ware oben (höher).
2. **Bedienung**: `Tool` und `Main.DragBuild`: Band quer über ein durchlaufendes Band ziehen und weiterziehen baut die Brücke von selbst, loslassen mündet wie bisher ein. Fehlt das Geld, hält das Ziehen an und nennt den Betrag. Die Vorschau dreht den Splitter zum Band, das hineinführt.
3. **Anzeigen**: Katalog, Gruppe Verbindungen (nicht in der Leiste). Draufzeigen ein bis zwei Zeilen (Durchsatz), Klick auf den Splitter zeigt jeden Ausgang. Pfeile an den Ausgängen nur beim Platzieren und Draufzeigen. Dazu `PlanArt`, `RegionView` (Bandlinien), `WorldView.Poles`, `Pick`, `HeightOf`.
4. **Prüfen**: alle Testteile, Spieltest im echten Spiel mit Ziehen über Bänder, unabhängige Gegenprüfer, dann `claude/project-thread-gs81hh` einmischen und den Commit dem Planet-Thread nennen.
