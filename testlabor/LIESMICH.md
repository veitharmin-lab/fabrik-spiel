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

- `vorlagen/0.14/` sind die Ausgangslagen aus Veiths Spieltest von 0.13, umgerüstet auf die Wasserregeln vom 1.1.2027: Jedes Kohlekraftwerk hat Grundwasserpumpen für volle Leistung, mit Rohr und Strom. Beim Öffnen stehen Pumpen und Kraftwerke schon unter voller Versorgung. Zeit, Geld, Verträge und Figur sind dieselben geblieben. `land`, `kontinent`, `planet` und `finale` sind seit dem 2.1.2027 neu: In den alten Lagen hatte die Heimatregion keine Minen und stand nach einer Minute dunkel. Die neuen stammen aus ganzen Spielen des Testspielers (`tests durchspiel 2 easy wueste ORDNER` und `24 easy wiese`); die ersten drei zeigen die Stelle, an der die Hälfte der Orte angeschlossen ist (Datei `-mitte`). Neu dazu kamen `trocken` und `ufer`, `bandklick` (Kohle und Kohlenstaub auf einem Band) und `ausbau` (eine Stunde gespielt, Geld für Stufen). Die beiden letzten baut `tests labor vorlagen ORDNER` ([LabScenes.cs](../tests/LabScenes.cs)).
- `anschluss`, `stadt`, `wachstum`, `band`, `forschung` und `konkurrenz` sind seit dem 2.1.2027 neu, weil die alten ihre Frage nicht mehr zeigten (Strom floss schon, nichts lief, Labore ohne Strom, Testkarte mit Skandal). Derselbe Aufruf baut sie auf echten Karten ([FactoryScenes.cs](../tests/FactoryScenes.cs)): `stadt` und `wachstum` sind dieselbe Stadt zur selben Zeit, `forschung` ist eine gespielte Region, auch für `katalog` und `leiste-unten` (erforscht ist nur der Rauchfilter, dadurch stehen Windrad und Solarmodul schon gesperrt im Katalog), `konkurrenz` geht von `land` aus. Die Figur steht jeweils so, dass alles Wichtige im Bild ist, auch neben dem Zettel. Ob jede noch zeigt, was sie soll, prüft [FactorySceneTests.cs](../tests/FactorySceneTests.cs). Danach ihre Zeilen in `PRUEFSUMMEN.txt` erneuern.
- `einstieg-a` bis `einstieg-d` (ab 1.1.2027) zeigen die erste Stadt mit einer, zwei und vier Minen und gerade ausgebaut, auf derselben Karte zur selben Tageszeit. `tests kette vorlagen ORDNER` baut sie neu, `tests kette` prüft, dass jede zeigt, was sie soll. Alte und neue Wachstumsregel stehen nebeneinander in [vergleich/einstieg.md](vergleich/einstieg.md).
- `rechenstadt-ohne`, `-fuenf`, `-zehn`, `-dunkel` und `naechstes-level` baut `tests stadtlagen testlabor/vorlagen/0.14` aus einer echten Karte neu und misst sie gleich. Danach ihre Zeilen in `PRUEFSUMMEN.txt` erneuern.
- `tests labor` vergleicht sie mit `PRUEFSUMMEN.txt`, damit sie niemand aus Versehen ändert. Während der Entwicklung müssen alte Stände nicht weiterlaufen (Veith, 1.1.2027). Ändert eine gewollte Regel die Lage oder das Format, werden die Vorlagen umgerüstet, und im Commit steht, warum. Den Weg beim Format nennt [fabrik.md](../docs/fabrik.md) unter „Spielstand“ (`tests staende schreiben`).
- `vergleich/vertraege-0.13.html` und `.json` sind der gemessene Vergleich der Verträge A bis D in 0.13, als Erinnerung. `vertraege-0.14.json` ist die Messung mit Wasser, die `tests labor` nachrechnet. Nach einer Minute hat A 1.273 statt 1.273 $, B 1.518 statt 1.519 $, C 874 statt 875 $, D 2.084 statt 2.084 $: Nur der Strom der Pumpen (20 kW je Stück) fehlt beim Verkauf von übrigem Strom. Seit das Kraftwerk mit feineren Druckstufen anfährt, sind es unterwegs in fünf von 244 Werten 1 oder 2 $ weniger, am Ende der Minute dasselbe. Eine neue Messung schreibt `tests labor messen DATEI`.
