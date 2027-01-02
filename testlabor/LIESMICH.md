# Testlabor

Feste Ausgangslagen zum Ausprobieren und Vergleichen. Jeder Start ist eine eigene Kopie, die Vorlage bleibt Byte für Byte, wie sie ist. Das gewöhnliche Spiel, seine Spielstände und seine Einstellungen fasst das Testlabor nie an. Es gehört zu jedem Teststand, nicht zur Veröffentlichung.

## Starten

- Im Teststand: `Testlabor.cmd` (Windows) oder `Testlabor.sh` (Linux).
- Aus dem Repository: `godot --path . -- --labor`
- Ohne Auswahl, unter Linux auch hinter `./Testlabor.sh`: `--labor=ID` beginnt diese Vorlage, `--labor=weiter` setzt die zuletzt gespielte Partie fort, `--labor=liste` nennt alle.
- Dazu nach Wunsch: `--geld=50000`, `--ort=228x270` (Platz der Figur), `--titel="Mein Versuch"`, `--labor-ordner=ORDNER` (anderer Katalog).

Partien liegen im Benutzerordner unter `testlabor/partien/`, je Partie ein Ordner mit Spielstand und `partie.json`.

## Eine Vorlage hinzufügen

1. Einen gewöhnlichen Spielstand nach `testlabor/vorlagen/NAME.json` legen. Klein und gezielt: Die Lage soll in wenigen Sekunden zeigen, worum es geht. Keine persönlichen Partien.
2. Einen Eintrag in `katalog.json` ergänzen:

```json
{"id": "bandklick", "datei": "bandklick.json", "gruppe": "fabrik",
 "titel": {"de": "Band anklicken", "en": "Click a belt"},
 "frage": {"de": "Was liegt auf dem Band, und wohin führt es?", "en": "What is on the belt, and where does it lead?"}}
```

   Die Frage ist das, was der Spieler beantworten soll, keine Anleitung. Freiwillig: `"halt": 60` hält nach so vielen Sekunden Spielzeit an und merkt sich Geld, Verträge und Strafen, `"ort": [x, y]` stellt die Figur dorthin.
3. `tests labor` prüft, dass jede Vorlage lädt, läuft, speichert und dass man darin bauen kann.

Eine Vorlage gehört in dieselbe Änderung wie das, was sie zeigt.

## Was fest bleibt

- `vorlagen/0.14/` sind die Ausgangslagen aus Veiths Spieltest von 0.13, umgerüstet auf die Wasserregeln vom 1.1.2027: Jedes Kohlekraftwerk hat Grundwasserpumpen für volle Leistung, mit Rohr und Strom. Beim Öffnen stehen Pumpen und Kraftwerke schon unter voller Versorgung. Zeit, Geld, Verträge und Figur sind dieselben geblieben. `land`, `kontinent`, `planet` und `finale` sind seit dem 2.1.2027 neu: In den alten Lagen hatte die Heimatregion keine Minen und stand nach einer Minute dunkel. Die neuen stammen aus ganzen Spielen des Testspielers (`tests durchspiel 2 easy wueste ORDNER log wasser`, das letzte Wort schaltet die Wasserregeln ein); die ersten drei zeigen die Stelle, an der die Hälfte der Orte hell ist (Datei `-mitte`), Land und Kontinent danach zehn Minuten weitergelaufen, damit Geld zum Bauen da ist. Neu dazu kamen `trocken`, `ufer`, `bandklick` (Kohle und Kohlenstaub auf einem Band), `kraftwerk3` (Kraftwerk 2 und 3 nebeneinander mit gleich viel Kohlenstaub) und `reinwasser` (dasselbe, aber zwischen Pumpen und Kraftwerk 3 fehlt die Aufbereitung), die letzten drei baut `tests labor vorlagen ORDNER` ([LabScenes.cs](../tests/LabScenes.cs)).
- `anschluss`, `stadt`, `wachstum`, `band`, `forschung` und `konkurrenz` sind seit dem 2.1.2027 neu, weil die alten ihre Frage nicht mehr zeigten (Strom floss schon, nichts lief, Labore ohne Strom, Testkarte mit Skandal). Derselbe Aufruf baut sie auf echten Karten ([FactoryScenes.cs](../tests/FactoryScenes.cs)): `stadt` und `wachstum` sind dieselbe Stadt zur selben Zeit, `forschung` ist eine gespielte Region, auch für `katalog` und `leiste-unten` (erforscht ist nur der Rauchfilter, dadurch stehen Windrad und Solarmodul schon gesperrt im Katalog), `konkurrenz` geht von `land` aus. Die Figur steht jeweils so, dass alles Wichtige im Bild ist, auch neben dem Zettel. Ob jede noch zeigt, was sie soll, prüft [FactorySceneTests.cs](../tests/FactorySceneTests.cs). Danach ihre Zeilen in `PRUEFSUMMEN.txt` erneuern.
- Die Stromszenen `windpark`, `speicher`, `nacht`, `abend`, `solar`, `oel`, `ausbau`, `abriss` und `kurort` sind seit dem 2.1.2027 neu, denn in den alten war es dunkel, leer oder nichts geschah. Derselbe Befehl baut sie auf echten Karten ([PowerScenes.cs](../tests/PowerScenes.cs)): Alles Wichtige steht beim Öffnen im Bild, und die Antwort geschieht in den ersten ein bis zwei Minuten (die Flaute kommt, die Batterien laden und liefern, die Sonne geht unter, der Abend wird knapp). `abriss` und `ausbau` haben Gehilfen, damit Abriss und Bau gleich geschehen und nicht erst, wenn die Figur hinläuft. `tests labor` prüft für jede genau das. Findet der Befehl für eine Szene auf 100 Karten keine passende, bricht er ab und nennt sie. Danach ihre Zeilen in `PRUEFSUMMEN.txt` erneuern. Die alten `oel` und `solar` liegen für `tests abriss` in `tests/spielstaende/labor/`.
- `einstieg-a` bis `einstieg-d` (ab 1.1.2027) zeigen die erste Stadt mit einer, zwei und vier Minen und gerade ausgebaut, auf derselben Karte zur selben Tageszeit. `tests kette vorlagen ORDNER` baut sie neu, `tests kette` prüft, dass jede zeigt, was sie soll. Alte und neue Wachstumsregel stehen nebeneinander in [vergleich/einstieg.md](vergleich/einstieg.md).
- `rechenstadt-ohne`, `-fuenf`, `-zehn`, `-dunkel` und `naechstes-level` baut `tests stadtlagen testlabor/vorlagen/0.14` aus einer echten Karte neu und misst sie gleich. Danach ihre Zeilen in `PRUEFSUMMEN.txt` erneuern.
- `tests labor` vergleicht sie mit `PRUEFSUMMEN.txt`, damit sie niemand aus Versehen ändert. Während der Entwicklung müssen alte Stände nicht weiterlaufen (Veith, 1.1.2027). Ändert eine gewollte Regel die Lage oder das Format, werden die Vorlagen umgerüstet, und im Commit steht, warum. Den Weg beim Format nennt [fabrik.md](../docs/fabrik.md) unter „Spielstand“ (`tests staende schreiben`).
- `frei`, `gebunden`, `bruch`, `bonus`, `angebot`, `lieferung` und `ausfall` baut seit dem 2.1.2027 [DealScenes.cs](../tests/DealScenes.cs), mit `tests labor vorlagen ORDNER`. In den alten Lagen hatte die Kleinstadt keine Minen und wurde nach Sekunden dunkel. Jetzt baut der Testspieler zwei Regionen vom Startgeld an selbst auf. Die erste ergibt sechs Szenen mit demselben Vertrag: A, B und C sind derselbe Augenblick (Angebot liegt da, unterschrieben, unterschrieben und ein Stück Kabel fehlt), D ist B kurz vor dem ersten Tagesbonus, `lieferung` ist B nach 27 Minuten, in `ausfall` hört das Kohleband kurz vor dem Kraftwerk auf. Dort hängen die Masten der Anlage mit an den anderen Kraftwerken: Minen und Pumpen laufen weiter, und nur die Kohle fehlt. Die zweite ist `angebot`, im ersten Augenblick, in dem der Strom nicht mehr für beides reicht: Nach der Unterschrift stehen sofort alle Kräne der Stadt, ohne sie baut sie weiter. Der Vertrag geht immer an eine Rechenstadt, weil die abends nicht mehr braucht als am Tag. Ob jede Szene noch zeigt, was ihre Frage verspricht, prüft [DealSceneTests.cs](../tests/DealSceneTests.cs) in `tests labor`.
- `vergleich/vertraege-0.14.json` ist die Messung der Szenen A bis D, die `tests labor` nachrechnet. Alle vier fangen mit 1.000 $ an. Nach einer Minute hat A 1.838 $, B 2.130 $ (336 $ vom Vertrag, dafür weniger übriger Strom verkauft), C 1.437 $ (268 $ Strafe, und die Rechenstadt zahlt nichts) und D 2.806 $ (mit 672 $ Bonus in Sekunde 20). Gefragt ist immer der Unterschied auf dem Konto, also 292 $ mehr in B als in A und 693 $ weniger in C als in B. Was der Zettel als Vertragsgeld oder Strafe nennt, ist nur ein Teil davon. Eine neue Messung schreibt `tests labor messen DATEI`. `vertraege-0.13.html` und `.json` sind derselbe Vergleich in 0.13 mit den alten Lagen, als Erinnerung. Die alten Lagen liegen für andere Prüfungen in `tests/spielstaende/labor/`.
