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

- `vorlagen/0.13/` sind die 24 Ausgangslagen aus Veiths Spieltest. Sie werden nie geändert, `tests labor` vergleicht sie mit `PRUEFSUMMEN.txt`. Braucht eine neue Version andere Lagen, kommt ein neuer Ordner daneben.
- `vergleich/vertraege-0.13.html` und `.json` sind der gemessene Vergleich der Verträge A bis D in 0.13. `tests labor` rechnet ihn nach. Ändert eine gewollte Regel die Zahlen, entsteht mit `tests labor messen DATEI` eine neue Messung neben der alten, und im Commit steht, warum.
- Jede Vorlage muss in jeder späteren Version spielbar bleiben. So zeigt das Testlabor nebenbei, dass alte Spielstände weiterlaufen.
