# Oberfläche: Farben und Material zum Einbauen

Stand 22.12.2026. Es geht nur um das Aussehen, nicht um das Layout. **Veith hat am 22.12.2026 „Stahl“ gewählt**, also `rahmen_stahl`. `rahmen_beton` und `rahmen_band` nicht einbauen. In Godot noch nicht getestet.

- **Raster:** 1 Bildpixel = 2 Einheiten im Spiel, wie bei den Fabrikgrafiken (`../../pixelstil/pixelstil.md`).
- **Größe:** Godot vergrößert die Ränder einer `StyleBoxTexture` nicht von selbst. Die Rahmenbilder darum vorher mit „Nearest“ auf 200 % bringen. `CanvasLayer` hat keinen Kamerazoom, also reicht dort `TextureFilter = Nearest`, solange das Fenster ganzzahlig skaliert. Sonst Linear auf doppelt vergrößerten Bildern.
- **Umsetzung:** ein gemeinsames `Theme` für alles, statt Farben an jedem Element zu setzen.

| Datei | Feste Ränder in Bildpixeln (links, oben, rechts, unten) | Einsatz |
| --- | --- | --- |
| `rahmen_stahl`, `rahmen_beton`, `rahmen_band` | 8, 8, 8, 10 | `PanelContainer`. Die untersten 2 Zeilen sind Schatten |
| `knopf`, `knopf_maus`, `knopf_gedrueckt`, `knopf_aus`, `knopf_gewaehlt` | 5 überall | `Button`: normal, hover, pressed, disabled. `gewaehlt` für das Werkzeug in der Hand |
| `mulde` | 3 überall | Hintergrund von Anzeigen |
| `leitung` | waagerecht kacheln, 16 breit | Stromanzeige, Füllung in der Mulde. Läuft Strom, wandert das Muster |
| `symbol_*`, `zeichen_*` | keine | Symbole immer 2-fach, nie krumm skalieren |

| Farbe | Wert | Nur dafür |
| --- | --- | --- |
| Fläche | `#262d35` | Hintergrund hinter Schrift |
| Knopf | `#4a5c69` | Alles Drückbare |
| Schrift | `#e2dfd2` | Zahlen und Namen |
| Nebenschrift | `#b0b5b1` | Beschriftungen |
| Kupfer | `#c47a50` | Strom |
| Fensterlicht | `#f0c878` | Hier kommt Strom an |
| Glut | `#ec9152` | Warnung, nur wenn wirklich etwas fehlt |

- **Schrift:** Barlow Medium und SemiBold (freie Lizenz OFL, Datei muss mit ins Spiel). Größen bei 1600 x 900: 34 Geld, 24 Überschrift, 18 alles andere, nie kleiner. Ziffern gleich breit schalten (OpenType `tnum`), sonst zappelt das Geld.
- **Verteilung (Veith):** Spielwelt und Oberfläche teilen sich die Arbeit. Was die Welt gut zeigen kann, zeigt sie, zum Beispiel dunkle Fenster und Rauch. Genaue Zahlen zeigt die Oberfläche.
- **Layout:** kommt später als eigenes Thema. Vorarbeit liegt in `../layout-spaeter/` und ist nicht abgestimmt.
- **Neu erzeugen:** `quelle/teile.py` zeichnet Rahmen, Knöpfe und Zeichen. Die Symbole kommen aus den Modellen in `kit.js`, nur kleiner gerendert.
