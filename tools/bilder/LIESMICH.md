# Zeichenprogramme für die Bilder im Spiel

Jeder Ordner hat die Bilder erzeugt, die heute in `game/pixel/atlas.png` und `game/ui/` liegen. Neue Bilder im gleichen Stil entstehen hier, nicht von Hand im Atlas. Stilregeln und Bildnamen stehen in [pixelstil.md](../../game/pixel/pixelstil.md).

| Ordner | Zeichnet | Start |
| --- | --- | --- |
| `werk` | Neuer Stil seit Januar 2027: Mine, Kraftwerk und Kraftwerk 2 (je sechs Stufen), Bänder und Kabel (je drei Typen), Kräne, Häuser, Mühle, Öfen, Fabriken für Windräder, Windräder, Batterie, Masten, Labor, Tiefpumpe, Güterbahnhof. Anleitung in [ANLEITUNG.md](werk/ANLEITUNG.md) | `bash los.sh mine`, einsetzen mit `python3 einbau.py mine kraftwerk band kabel kran verarbeitung fabriken wind oel labor bahnhof kraft2` |
| `gebaeude` | Grundausstattung: Band, Mine, Kraftwerke, Kohlemühle, Figur, Gelände | `bash kit.sh` |
| `labor` | Labor und seine Symbole | `node kitshot.mjs`, einsetzen mit `einbau_labor.py` |
| `wind` | Windräder, Fabriken, Erze, Batterie | `bash los.sh "1 2 3"`, einsetzen mit `einbau_wind.py` |
| `solar1`, `solar2` | Solarmodule, Wechselrichter, Sandspeicher, Spiegel, Turm | `bash los.sh solar1`, `bash los_solar2.sh` |
| `oel1`, `oel2` | Pumpe, Rohre, Tanks, Raffinerie, Dieselgeneratorfarm | `bash los_oel1.sh`, `bash los_oel2.sh` |
| `fernleitung` | Umspannwerk und Fernmasten | `windshot.mjs`, einsetzen mit `einbau_wind.py` |
| `gueterbahnhof` | Güterbahnhof mit Kran | `bash los.sh` |
| `baender` | Splitter und Bandbrücke | `bash los.sh`, einsetzen mit `python3 einbau.py ORDNER_DES_SPIELS` |
| `ebenen` | Werke und Orte auf Land, Kontinent und Planet | `bash ebenen.sh` |
| `ansehen` | Gruppen und Konkurrenzfirmen | `bash los.sh` |
| `zeichen` | Kleine Zeichen der Oberfläche (Münze, Schloss, Buch, Stern, Blitz ...), braucht nur Python mit Pillow | `python3 zeichen.py`, zum Ansehen `python3 zeichen.py schau.png` |
| `forschung` | Kamera am Mast und Rauchfilter im Forschungsfenster, braucht nur Python mit Pillow | `python3 mal.py` |
| `startbild` | Hintergrund des Startbildschirms | `bash start.sh` |

Kraftwerk 2 (`werk/kraft2.js`): Kern und Maße je Richtung stehen in `ORT`, was je Stufe dazukommt in `PLAN`, `OBER` (zweites Geschoss der Halle), `KESSEL` (Kesselturm) und `TURM` (Kühltürme). Daraus rechnet `punkte()` die Mündungen für Rauch und Dampf in `game/pixel/werk.json`, `einbau.py` ruft das mit auf. Der ganze Satz dauert knapp zwei Minuten (`bash los.sh kraft2 '' 2`).

Was `werk` zeichnet, ersetzt die älteren Bilder gleichen Namens. Die alten Ordner nicht mehr einsetzen, ohne danach `werk/einbau.py` mit allen Sätzen laufen zu lassen, sonst kommt der alte Stil zurück.

Vorher im jeweiligen Ordner einmal `npm i` (holt three und esbuild, in `ebenen` und `startbild` heißt es `npm i three esbuild`) und `mkdir -p out`. Gebraucht werden Node, Playwright mit Chromium und Python mit Pillow und NumPy. `node_modules`, `out` und `windb.js` gehören nicht ins Repository.

Die Ordner sind so abgelegt, wie sie zuletzt gelaufen sind, deshalb kommen `scene.js`, `styles.js` und `comp.glsl.js` mehrfach vor: Jeder Satz hat seinen eigenen Stand, und nur damit entstehen wieder dieselben Bilder. Nachgeprüft am 31.12.2026 für `baender`: neu gezeichnet und eingesetzt ist der Atlas Bildpunkt für Bildpunkt gleich. Die anderen sind unverändert übernommen, aber nicht noch einmal gelaufen. Die Skripte `sichern*.sh` legen Ergebnisse im Projektordner ab, ein anderes Ziel nehmen sie als ersten Wert.
