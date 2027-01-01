# Splitter und Bandbrücke

Ein Splitter verteilt ein Band auf bis zu drei. Auf einer Bandbrücke kreuzen sich zwei Bänder, ohne sich zu berühren. Beide gibt es von Anfang an.

## Regeln (`sim/Junctions.cs`)

- **Splitter** (`EntityKind` 41, 20 $, ein Feld): Eingang hinten, bis zu drei Ausgänge (geradeaus, rechts, links), jede Ware für sich reihum (`Splitter.Turns`), sonst bekäme bei zwei Waren im Wechsel jeder Ausgang nur eine davon. Volle oder geschlossene Ausgänge überspringt er, das Band verliert nie Tempo. Zur Seite öffnet er nur, wenn dort etwas wegführt oder anfängt. Ein Band, das nur nebenher läuft, bekommt nichts. Wird ein Ausgang abgerissen, läuft seine Ware zur Mitte zurück und nimmt einen anderen.
- **Bandbrücke** (`EntityKind` 42, 10 $, ein Feld): zwei unabhängige Bahnen, Ost-West oben, Nord-Süd darunter. `Dir` sagt beide Richtungen, siehe `Crossing.WaysOf`, so dreht `R` und jeder Bauplan richtig. Die Richtung kommt von selbst aus den Bändern an den Enden (`World.AlignCrossings`), mehrere hintereinander zählen als eine.
- Beide dürfen auf ein liegendes oder geplantes Band gesetzt werden (Ware bleibt, Bandpreis zurück). Nochmal darüber dreht nur. Sie brauchen keinen Strom, Kabel und Rohre laufen darunter durch, man läuft darüber.
- **Bauplan drehen** (`Blueprint.Turn`, `Lay`, `Tight`, `Shift`, `Kept`): Trifft nach dem Drehen noch alles, bleibt jedes Gebäude stehen. Sonst:
  - Direkt an einer Brücke rückt das Gebäude zur Seite, mit allem, was ohne Band dazwischen hineinliefert. Stehen sich dabei zwei im Weg, etwa an beiden Bahnen derselben Brücke, rücken sie zusammen. Passt die Kette nicht als Ganzes, rückt das Gebäude allein, wenn es das auch in 0.12 tat. Seine Zubringer rücken nach, wenn Platz ist, sonst reißen sie ab. Passt auch das nicht, bleibt es stehen und bekommt ein Band, das auf der anderen Bahn landen kann.
  - Direkt an einem Splitter gilt dasselbe, aber nur, wenn das Feld neben ihm belegt ist. Sonst bleibt das Gebäude wie an gewöhnlichen Bändern stehen und bekommt ein Band.
  - Was ohne Band in ein Kraftwerk, eine Mühle, eine Fabrik oder den Güterbahnhof lieferte und nicht mehr träfe, rückt in einem zweiten Durchgang nach (`follow`). Der verdirbt keinem etwas (`Spoils`): Vor anderen Rutschen bleibt Platz für ihr Band, und kein Band läuft neu in ein Gebäude. Ist kein Platz, reißt es ab.
  - Ein Koker mit Rohren rückt nur, wo er auch in 0.12 rückte: wenn er direkt an einer Brücke oder einem Splitter steht oder seine Rutsche nach dem Drehen auf so einem Feld landet. Dabei verliert er seine Rohre. Sonst bleibt er stehen, und trifft er so nicht mehr, reißt sein Koks ab.
  - Nie weniger als in 0.12: `Turn` rechnet auch die Lage, die 0.12 ergeben hätte, und zählt in beiden, wie viele Rutschen, Bänder, Splitter und Brücken noch alles erreichen, was sie im Bauplan erreichten. Die neue gilt, wenn sie mindestens so viele hält. Gezählt wird in einer kleinen eigenen Welt (`World.Links`), also nach denselben Regeln, nach denen die Ware läuft. Das sichert die Summe im ganzen Bauplan, nicht jede einzelne Verbindung: Eine kann abreißen, die in 0.12 hielt, wenn dafür eine andere hält.
  - In sehr großen, vollen Bauplänen ist nach `MaxWork` angesehenen Teilen Schluss, für beide Durchgänge zusammen. Was dann noch an einer Brücke hängt, rückt nur noch allein. Die Lage aus 0.12 und das Zählen kosten wenig und zählen nicht dazu.
  - Bekannte Grenzen: Ein Bauplan mit 63 oder 64 Feldern Kantenlänge kann gedreht durch nachgerückte Gebäude und neue Bänder breiter als 64 werden. Er lässt sich hinlegen, aber die Kopie nicht am Stück wieder merken. Und die Reichweite der Masten zählt beim Nachrücken nicht, selten braucht ein Gebäude danach einen neuen Mast.
- Geplante Bänder unter einem Bauplan zählen wie gebaute.
- Spielstand: freiwilliges Feld `Junctions`, gehört zur Region. Bänder, Bahnen und Splitter sind `Conveyor`, die Reihenfolge baut `World.OrderBelts`.
- Für die Grafik: `World.Hands` (gibt der Nachbar hier etwas hinein?), `World.Takes` (nimmt er es an?), `World.LeadsOut` (führt dieser Ausgang irgendwohin, stimmt auch in der Pause; `Splitter.IsOpen` erst nach dem nächsten Schritt), `Crossing.Lane`, `World.ItemsOn`, `World.RateOf(SplitterLane)`.
- Tests: `tests baender 60` (60 zufällige Karten, danach die gedrehten Baupläne), gedrehte Baupläne allein `tests drehen`. Der Lauf ohne Teil enthält `baender` nicht. Splitter und Brücken kommen auch in den Teilen zufall, logic, regionen und ganzes vor. Die gebauten Tests nicht woanders hinkopieren, sonst finden einige Teile `tests/spielstaende/` nicht.

## Bedienung (`game/Main.cs`)

- **Band quer über ein durchlaufendes Band ziehen** (`DragBuild`, `LayBelt`, `LayBridge`): Auf dem Band steht am Mauszeiger, was geht. Loslassen oder abbiegen mündet ein, weiterziehen macht aus dem Feld eine Brücke. Ob es eine wird und wie herum sie liegt, sagt `World.BridgeFor`, Geplantes zählt wie Gebautes. An Anfang, Ende und Kurve einer Linie und wo von drüben schon etwas einmündet, gibt es keine Brücke. Führte die Brücke gegen ein Hindernis, mündet das Band ein (`GoesOn`). Ein Feld zu weit gezogen: Zurückziehen nimmt die Brücke wieder weg (`TakeBack`). Reicht das Geld nicht, hört das Ziehen davor auf und nennt den Betrag.
- **Splitter und Bandbrücke** stehen im Katalog unter Verbindungen. In der Leiste liegen sie am Anfang nicht, man kann sie wie alles andere hineinziehen. In der Hand drehen sie sich auf jedem Feld so, wie die Bänder dort laufen (`FitDir`, `World.FittingDir`), `R` dreht danach anders.
- **Hinweise:** beim Draufzeigen Durchsatz in ein bis zwei Zeilen und Pfeile an den offenen Ausgängen, beim Platzieren an allen. Ein Klick auf den Splitter zeigt jeden Ausgang einzeln, die Brücke hat kein Fenster.

## Bild (`game/Junctions.cs`)

- Reihenfolge: Bänder, untere Bahnen und Splitter, ihre Ware, dann mit den stehenden Dingen von hinten nach vorn die Brückendecks mit der oberen Ware (`DrawDeck`). Ein Deck zeichnet Ware vom Nachbarfeld noch einmal, wenn sie halb auf der Rampe liegt.
- Mehrere Brücken nebeneinander haben ein durchgehendes Deck (`EndsOf`). Der Teller im Splitter dreht sich mit jedem Teil ein Viertel weiter (`PlateFrame`).
- Bauplanbilder in `game/PlanArt.cs`, Linien von Weitem in `game/RegionView.cs`. Bildnamen in `game/pixel/pixelstil.md`.
- Ansehen: `--baender=alle` (jede Lage) und `--baender=werk` (ein Kohleband für drei Kraftwerke). Durchspielen: `--playtest=baender`, mit `,ORDNER` dahinter macht es Bilder.
