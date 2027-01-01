# Wasser für Kohlekraftwerke: Entwurf

Teil 3 aus Veiths Grafikauftrag vom 1.1.2027. Gebaut ist Stufe 1 (Kohle und Wasser) auf einem eigenen Zweig, nichts davon ist beschlossen. Die offenen Regeln stehen unten.

## Regeln
- **Wer braucht Wasser:** neue Kohlekraftwerke in Regionen mit `World.Wet`. Kraftwerk 1 trinkt 5 kg/s, Kraftwerk 2 15 kg/s bei voller Leistung, weniger bei weniger Leistung. Upgrades ändern daran nichts ([Water.cs](../sim/Water.cs) `ThirstOf`). Kraftwerk 2 verbrennt wie bisher Kohle oder Kohlenstaub, mit Wasser also schon Stufe 2 aus Veiths Liste. Ein Ausbau von Stufe zu Stufe ist nicht gebaut.
- **Woher:** Die Grundwasserpumpe steht überall, 10 kg/s, 300 kW, die erste je Region ist umsonst. Sie hat vorn und hinten denselben Anschluss, mehrere lassen sich hintereinander stellen. Die Uferpumpe steht halb im Fluss oder See, 40 kg/s, 200 kW.
- **Rohre:** dieselben wie beim Öl, blau, sobald Wasser darin ist. Öl und Wasser lassen sich nicht verbinden (`Clash`). Ein Rohr trägt höchstens 40 kg/s. Fließt von zwei Seiten etwas gegeneinander, hebt es sich auf.
- **Verteilung** (`Deal`): Keine Strömungsrechnung. Alle zwei Sekunden holen alle Kraftwerke gleichzeitig, jedes nach seinem Bedarf, von der nächsten Pumpe, die noch etwas hat, auf dem kürzesten Weg mit Platz. Ist die Pumpe erschöpft oder ein Rohr voll, kommt der Rest von der nächsten oder über einen Umweg. Reicht es nicht, bekommt jeder denselben Anteil, und was einer nicht braucht, bleibt den anderen. Wer keine Kohle hat oder wenig liefert, hält den anderen nichts zurück (`ClaimOf`). Leitungen, zwischen denen eine Druckstation sitzt, rechnen zusammen (`WaterGrid`): Davor und dahinter bekommt jeder denselben Anteil, und niemand verliert Wasser an eine Station, hinter der eigene Pumpen stehen. Woran es liegt, sagt `WaterLackOf`.
- **Lange Strecken:** Bis 60 Felder voller Druck, danach je 10 Felder ein Zehntel weniger. Es zählt der Weg von der Pumpe oder Druckstation, aus der das Wasser kommt. Ein Brunnen neben dem Kraftwerk hebt den Verlust auf dem langen Weg vom See also nicht auf, er gibt nur sein eigenes Wasser dazu. Eine Druckstation (200 kW) fängt wieder bei voll an, schiebt aber nur in eine Richtung und höchstens 40 kg/s. Ging schon davor Druck verloren, fehlt er auch allen dahinter.
- **Kaltstart und Stromausfall:** Pumpen und Druckstationen schaffen ohne Strom ein Viertel. Damit läuft das erste Kraftwerk an und versorgt dann seine Pumpe, auch in der Wüste. Strom bekommen Pumpen und Druckstationen vor allen anderen in der Fabrik (`FeedFactory`, `PowerFactory`), sonst käme eine große Anlage nach einem Ausfall nicht mehr hoch.
- **Anschluss:** Jedes Kraftwerk hat vorn und hinten einen, innen verbunden. Einer ist immer zu sehen, und übereinander stehende Kraftwerke reichen das Wasser weiter.
- **Weggehen:** Eine verlassene Region rechnet mit dem, was ihre Pumpen auf Dauer schaffen (`SettleWater`), nicht mit dem Augenblick.
- **Ohne Wasser** liefert ein Kraftwerk weniger oder nichts und sagt im Fenster, warum (`PlantLimit.NoWater`, `LittleWater`).

## Alte Spielstände
Format 3, eigene Datei `spielstand3.json`. Der alte Stand wird nur gelesen und bleibt liegen, so wie beim Wechsel auf Format 2 (siehe [fabrik.md](fabrik.md), Spielstand). Kraftwerke aus alten Ständen laufen ohne Wasser mit voller Leistung weiter (`Plant.NeedsWater` ist falsch), erst neue brauchen welches. Karten der Tests und ältere Prüfungen sind trocken (`Wet` falsch), dort ändert sich nichts.

## Prüfen
`tests wasser` (WaterTests, WaterShareTests und WaterGridTests, dort 250 zufällige Leitungen gegen eine unabhängige Rechnung), `tests regionen` (Weggehen ohne Pumpen), dazu `tests zufall` (jede dritte Karte nass), `tests logic` (Wiederholung mit Wasser) und `tests durchspiel 171 normal wueste wasser`. Mit Maus und Tasten: `--playtest=wasser`. Bilder: `--wasser=alle`, `--wasser=werk`, dahinter `--wasser-plan=hand`, `kraftwerk` oder `liste`.

## Offen, entscheidet Veith
1. Durchläuft jedes Kraftwerk einzeln alle sechs Kohlestufen, oder ist Kraftwerk 1 die Stufe 1 und Kraftwerk 2 die Stufen 2 bis 6?
2. Braucht schon das allererste Kraftwerk Wasser? Im Entwurf ja, dafür ist die erste Pumpe umsonst.
3. Schaffen Pumpen ohne Strom ein Viertel? Im Entwurf ja.
4. Laufen Kraftwerke aus alten Spielständen für immer ohne Wasser? Im Entwurf ja. Was dort nur geplant war, auch in Bauplänen, gilt als neu und braucht Wasser.
5. Sind Pumpen, Rohre und Druckstation von Anfang an frei? Im Entwurf ja, ohne Forschung.

Folgen, die man kennen sollte: Jede weitere Region übernimmt die Regel aus der, aus der man kommt. Eine Region dauert mit Wasser rund eine Stunde länger (Testspieler: 12 bis 13 statt 11 bis 12 Stunden).

Nicht gebaut: Stufen 2 bis 6 (Kohlenstaub mit Wasser, aufbereitetes Wasser, Kalk, Sauerstoff), Wasserspeicher, Kühlkreislauf. Die Hilfsstoffe der Stufe 6 sind noch offen.
