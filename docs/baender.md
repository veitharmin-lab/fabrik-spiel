# Splitter und Bandbrücke

Auftrag von Veith (25.12.): „splitter und eine möglichkeit förderbänder zu kreutzen.“
Eingebaut am 25.12.: Simulation, Bilder, Bedienung, Hinweise und Tests.

## Regeln (`sim/Junctions.cs`)

- **Splitter** (`EntityKind` 41, 20 $, ein Feld): Eingang hinten, bis zu drei Ausgänge (geradeaus, rechts, links), jede Ware für sich reihum (`Splitter.Turns`), sonst bekäme bei zwei Waren im Wechsel jeder Ausgang nur eine davon. Volle oder geschlossene Ausgänge überspringt er, das Band verliert nie Tempo. Zur Seite öffnet er nur, wenn dort etwas wegführt oder anfängt. Ein Band, das nur nebenher läuft, bekommt nichts. Wird ein Ausgang abgerissen, läuft seine Ware zur Mitte zurück und nimmt einen anderen.
- **Bandbrücke** (`EntityKind` 42, 10 $, ein Feld): zwei unabhängige Bahnen, Ost-West oben, Nord-Süd darunter. `Dir` sagt beide Richtungen, siehe `Crossing.WaysOf`, so dreht `R` und jeder Bauplan richtig. Die Richtung kommt von selbst aus den Bändern an den Enden (`World.AlignCrossings`), mehrere hintereinander zählen als eine.
- Beide dürfen auf ein liegendes oder geplantes Band gesetzt werden (Ware bleibt, Bandpreis zurück). Nochmal darüber dreht nur. Sie brauchen keinen Strom, Kabel und Rohre laufen darunter durch, man läuft darüber.
- Bauplan: Sitzt eine Rutsche direkt an einer Brücke und passt nach dem Drehen nicht mehr, rückt das Gebäude zur Seite, mit allem, was ohne Band dazwischen hineinliefert (`Blueprint.Turn`, `Tight`, `Shift`). Stehen sich dabei zwei im Weg, etwa an beiden Bahnen derselben Brücke, rücken sie zusammen. Ist kein Platz, bleibt das Gebäude stehen und bekommt ein Band, das auf der anderen Bahn landen kann. An einem Splitter rückt es nur, wenn das Feld neben ihm belegt ist. Sonst bleibt es dort wie an gewöhnlichen Bändern stehen und bekommt ein Band. Was ohne Band in ein stehendes Gebäude lieferte und es nicht mehr träfe, rückt dahinter nach, auch hinter einem Kraftwerk (zweiter Durchgang mit `follow`, er zählt nur, wenn dadurch weniger abreißt). Dabei verdirbt es keinem etwas (`Spoils`): Ein Koker mit Rohren bleibt stehen, sein Koks reißt dann ab wie in 0.12, vor anderen Rutschen bleibt Platz für ihr Band, und kein Band läuft neu in ein Gebäude. Nur die Reichweite der Masten zählt nicht, selten braucht ein nachgerücktes Gebäude einen neuen Mast. Ist kein Platz, reißt es ab. In sehr großen, vollen Bauplänen hört das Nachrücken nach `MaxTries` Lagen auf, was dann noch steht, bleibt stehen. Direkt an einer Brücke rückt ein Koker auch mit Rohren, wie in 0.12, und verliert sie. Trifft ohne Nachrücken noch alles, bleibt jedes Gebäude stehen wie in 0.12. Geplante Bänder unter einem Bauplan zählen wie gebaute.
- Spielstand: freiwilliges Feld `Junctions`, gehört zur Region. Bänder, Bahnen und Splitter sind `Conveyor`, die Reihenfolge baut `World.OrderBelts`.
- Für die Grafik: `World.Hands` (gibt der Nachbar hier etwas hinein?), `World.Takes` (nimmt er es an?), `World.LeadsOut` (führt dieser Ausgang irgendwohin, stimmt auch in der Pause; `Splitter.IsOpen` erst nach dem nächsten Schritt), `Crossing.Lane`, `World.ItemsOn`, `World.RateOf(SplitterLane)`.
- Tests: `Fabrik.Tests baender 60`, gedrehte Baupläne allein `drehen`. Dazu stehen beide in den Teilen zufall, logic, regionen und ganzes. Das Ausgabeverzeichnis muss im Repo liegen, sonst finden die Tests die alten Spielstände nicht.

## Bedienung (`game/Main.cs`)

- **Band quer über ein durchlaufendes Band ziehen** (`DragBuild`, `LayBelt`, `LayBridge`): Auf dem Band steht am Mauszeiger, was geht. Loslassen oder abbiegen mündet ein wie bisher, weiterziehen macht aus dem Feld eine Brücke. Ob es eine wird und wie herum sie liegt, sagt `World.BridgeFor`, Geplantes zählt wie Gebautes. An Anfang, Ende und Kurve einer Linie und wo von drüben schon etwas einmündet, gibt es keine Brücke. Führte die Brücke gegen ein Hindernis, mündet das Band ein (`GoesOn`). Ein Feld zu weit gezogen: Zurückziehen nimmt die Brücke wieder weg (`TakeBack`). Reicht das Geld nicht, hört das Ziehen davor auf und nennt den Betrag.
- **Splitter und Bandbrücke** stehen im Katalog unter Verbindungen, nicht in der Leiste. In der Hand drehen sie sich auf jedem Feld so, wie die Bänder dort laufen (`FitDir`, `World.FittingDir`), `R` dreht danach anders.
- **Hinweise:** beim Draufzeigen Durchsatz in ein bis zwei Zeilen und Pfeile an den offenen Ausgängen, beim Platzieren an allen. Ein Klick auf den Splitter zeigt jeden Ausgang einzeln, die Brücke hat kein Fenster.

## Bild (`game/Junctions.cs`)

- Reihenfolge: Bänder, untere Bahnen und Splitter, ihre Ware, dann mit den stehenden Dingen von hinten nach vorn die Brückendecks mit der oberen Ware (`DrawDeck`). Ein Deck zeichnet Ware vom Nachbarfeld noch einmal, wenn sie halb auf der Rampe liegt.
- Mehrere Brücken nebeneinander haben ein durchgehendes Deck (`EndsOf`). Der Teller im Splitter dreht sich mit jedem Teil ein Viertel weiter (`PlateFrame`).
- Bauplanbilder in `game/PlanArt.cs`, Linien von Weitem in `game/RegionView.cs`. Bildnamen in `game/pixel/pixelstil.md`.
- Ansehen: `--baender=alle` (jede Lage) und `--baender=werk` (ein Kohleband für drei Kraftwerke). Durchspielen: `--playtest=baender`, mit `,ORDNER` dahinter macht es Bilder.
