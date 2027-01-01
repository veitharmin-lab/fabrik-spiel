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
- **Vier Stufen auf jeder Karte** (`UiTheme`, Bausteine in `UiBlocks`): Titel `Title` 24 kräftig, was es ist. Wirkung `Effect` 20 kräftig und am hellsten, was es bringt, höchstens zwei Zeilen. Kosten `Cost` 18 kräftig auf dunklem Schild mit Münze oder Lagerkiste, blass wenn es nicht reicht. Voraussetzung `Need` 18 in Nebenschrift mit Schloss, erfüllt mit Haken. Alles Übrige 18.
- **Verteilung (Veith):** Spielwelt und Oberfläche teilen sich die Arbeit. Was die Welt gut zeigen kann, zeigt sie, zum Beispiel dunkle Fenster und Rauch. Genaue Zahlen zeigt die Oberfläche.
- **Layout:** kommt später als eigenes Thema. Vorarbeit liegt in `../layout-spaeter/` und ist nicht abgestimmt.
- **Neu erzeugen:** `quelle/teile.py` zeichnet Rahmen, Knöpfe und Zeichen. Die Symbole kommen aus den Modellen in `kit.js`, nur kleiner gerendert.

## Icons für die Upgrades

Fünf Bilder, alle 30 x 26 Bildpixel (im Spiel 60 x 52), Hintergrund durchsichtig. Sie sitzen links am Feld.

| Datei | Upgrade im Code | Was man sieht |
|---|---|---|
| `upgrade_minen.png` | `Upgrade.MinerSpeed` | Förderrad mit Schwungstrichen: schneller |
| `upgrade_baender.png` | `Upgrade.BeltSpeed` | Band, Kohle zieht Striche hinter sich her: schneller |
| `upgrade_kraftwerke.png` | Forschung „Heiße Kessel“ (`HotBoilers`) | offener Kessel mit großem Feuer: stärker |
| `upgrade_kabel.png` | `Upgrade.CableCapacity` | dünnes Kabel, davor ein dickes: mehr Strom passt durch |
| `upgrade_gehilfe.png` | Gehilfen kaufen (alle Stufen) | zwei Gehilfen: mehr |

- Laden mit `UiTheme.Picture("upgrade_minen")`, Text linksbündig.
- Mit den Rändern des Knopfs (6 oben, 10 unten) braucht ein Feld mindestens 68 Einheiten Höhe. Die Felder sind derzeit 58 hoch.
- Gesperrt nicht mit Godots Standard abdunkeln (Deckkraft 0,4), dann verschwinden Band und Gehilfen fast. Vorschlag: `t.SetColor("icon_disabled_color", "Button", new Color(0.8f, 0.8f, 0.8f, 0.7f));`
- Erzeugt mit `quelle/upgrades.py`, Aufrufe für die Rohbilder stehen dort oben.
