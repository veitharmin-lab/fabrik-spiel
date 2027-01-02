# Pixel-Stil: Anleitung zum Einbauen

Stil „Pixel, dunkler“, von Veith am 22.12.2026 gewählt. Alles hier wurde in Godot 4.8 (gl_compatibility) in einer eigenen Probeszene gezeichnet und angesehen, siehe `vorschau.png` und `vorschau-nah.png`. In das Spiel selbst ist noch nichts eingebaut, und die C#-Seite ist nicht getestet.

Größen, Richtungen und Anschlüsse passen zum Stand der ersten spielbaren Version auf GitHub (22.12.2026).

## Dateien

| Datei | Zweck |
| --- | --- |
| `atlas.png` | Alle Einzelbilder mit durchsichtigem Hintergrund |
| `atlas.json` | Name → `[x, y, breite, höhe, versatzX, versatzY]` in Bildpixeln |
| `pixel.gdshader` | Scharfe, gleich große Pixel bei jeder Zoomstufe |
| `boden.gdshader` | Boden mit Wiese, Erde und Kohlegrund ohne Kachelraster |
| `gelaende.md`, `gelaende/` | Biome, Wasser, Felsen, Wald, Brücken, Wege und Strommast, mit eigener Anleitung |
| `kraftwerk2-kohlemuehle.md` | Kohlemühle, Kraftwerk 2 und Kohlenstaub, eigene Anleitung |
| `staedte.md`, `stadt/` | Fünf Stadttypen mit Boden, Straßen und Anschlüssen |
| `tag-und-nacht.md` | Farbstimmung für Abend und Nacht |
| `beispiel_probe.gd` | Zeichnet die Vorschau, zeigt Reihenfolge und Aufrufe |
| `tools/bilder/` | Code, der alle Bilder erzeugt, je Satz ein Ordner. Änderungen dort machen, nicht im Bild malen |

## Grundregeln

- **Raster:** 1 Bildpixel = 2 × 2 Einheiten im Spiel. Ein Feld (64 × 50) ist also 32 × 25 Bildpixel. `TileW` und `TileH` bleiben.
- **Zeichnen:** `ziel = ursprung + versatz * 2`, Größe `* 2`. Ursprung ist die linke obere Ecke des Gebäudes oder Feldes. Bei `figur_*`, `gehilfe_*` und `baum_*` ist er der Punkt am Boden.
- **Filter:** `pixel.gdshader` auf den Knoten legen, der den Atlas zeichnet, dazu `TextureFilter = Linear`. Mit „Nearest“ werden die Pixel beim Standardzoom 0,7 ungleich groß. Atlas ohne verlustbehaftete Kompression laden.
- **Positionen:** Stehende Dinge auf gerade Einheiten runden. Kohle, Figur und Gehilfen dürfen weich gleiten.
- **Schatten:** Eigene Bilder mit `_schatten`. Reihenfolge: Boden, Rohre, Solarmodule, Bänder, Kohle auf Bändern, Kabel, alle Schatten, dann Gebäude von hinten nach vorn. Nur unter Solarmodulen und Spiegeln kommen Kabel vorher, und über einer Bandbrücke nach ihrem Deck. Die Schattenbilder von Kabeln, Kohlefeldern und Bäumen direkt vor dem jeweiligen Bild zeichnen.
- **Licht:** Kommt überall von links vorn. Bilder deshalb nie spiegeln, es gibt jede Richtung einzeln.
- **Richtungen:** `E S W N` = `Dir.East, South, West, North`.

## Bildnamen

### Band
Drei Bandtypen: `band_` dunkler Stahl, `band2_` mit gelbem Rand, `band3_` mit hellen Rippen und breitem Rahmen. Welcher Typ zu sehen ist, sagt `Looks.Belt` aus dem Level von „Schnellere Bänder“. Das ist nur Anzeige, im Simulationskern gibt es keine Bandtypen. Der Typ ersetzt unten `band`.
- `band_{Richtung}_{0-7}`: gerade. `_offen_l`, `_offen_r`, `_offen_lr` vor der Bildnummer lässt das Geländer weg, wo von der Seite etwas zuläuft. Links und rechts in Laufrichtung gesehen. Beispiel: `band_E_offen_l_3`.
- `band_{Eintrittsseite}_nach_{Richtung}_{0-7}`: Kurve, passend zu `EntrySide`. Beispiel: `band_W_nach_S_0`.
- `band_anfang_{Richtung}`: schließt ein Band ohne Zulauf von hinten. `band_ende_{Richtung}`: Rolle am freien Ende. Beide über das Band zeichnen.
- Die Bänder sind leer. Ware liegt immer als eigenes Bild darauf, nie im Band selbst.
- Acht Bilder bewegen die Rippen um ein Viertelfeld. Bild = `floor(weg_in_feldern * 32) % 8`. Damit laufen sie so schnell wie die Kohle. Ein volles, stehendes Band läuft bis zur nächsten Rippe aus und steht dann (`Junctions.cs`, `FrameOf`).
- `kohle_{0-3}`: Kohlestück, Ursprung ist die linke obere Ecke eines Feldes, dessen Mitte die Kohle markiert. Auf dem Band 8 bis 9 Einheiten höher zeichnen.

### Splitter und Bandbrücke (1 × 1)
Auch Splitter und Brücke gibt es in drei Typen (`splitter2_`, `bandbruecke3_` und so weiter), passend zum Band.
- `splitter_{Richtung}_{0-7}`: Gehäuse. Die Zahl sagt, welche Ausgänge offen sind: 1 geradeaus, 2 rechts, 4 links. Zu ist eine Klappe davor. Der Eingang hat Backen vor einer dunklen Öffnung wie jedes Bauwerk.
- `splitter_teller_{0-7}`: Drehteller, wird darübergezeichnet. Acht Bilder sind eine Vierteldrehung.
- `bandbruecke_{E|W}_{frei|l|r|lr}_{0-7}`: Deck mit Rampen für das Band nach Osten oder Westen, 9 Bildpunkte höher als ein Band. `l` und `r`: links oder rechts (im Bild) steht noch eine Brücke, dort geht das Deck gerade weiter. `bandbruecke_innen_{frei|l|r|lr}` ist der Schatten darunter und kommt vor dem Deck. Unten hindurch läuft das gewöhnliche `band_N` oder `band_S`.
- `last_splitter`, `last_bandbruecke`: getragene Bauteile.

Quelle: `tools/bilder/werk/band.js`. Die erste Fassung liegt noch in `tools/bilder/baender/`.

### Mine (2 × 2)
Jede Lage ist ein eigenes Bild, damit man sieht, was wirklich passiert. Reihenfolge in `Buildings.cs`, `DrawMiner`:
1. `mine_{Richtung}_{Stufe 1-6}` mit `_schatten`. Alle Stufen haben dieselbe Grundfläche und Rutsche. 5 und 6 haben ein deutlich größeres Rad und mehr Maschine.
2. `mine_{Richtung}_licht`: helle Fenster, nur mit Strom.
3. `halde_{kohle|eisen|kupfer|lithium|quarz}_{Richtung}`: was vor dem Rad im Boden liegt.
4. `brocken_{Ware}` in den Schaufeln, die schon durch die Halde sind, dann `rad_{Richtung}_{Stufe}_{0-7}`. Acht Bilder drehen das Rad um eine Schaufel, drei Schaufeln sind ein gefördertes Stück. Das Rad hängt am Fortschritt der Mine, nicht an der Uhr: schneller fördern heißt schneller drehen, und wenn die Mine nicht abgeben kann, steht es mit vollen Schaufeln.
5. `trichter_{Ware}_{Richtung}_{1-3}`: wartende Ware im Trichter.
6. Die Rutsche ist leer. Wartende Ware zeichnet der Code darauf, in Einheiten ab Ursprung: E 87, 55 bis 130, 63. W 41, 55 bis -2, 63. S 32, 35 bis 32, 90. N 32, 24 bis 32, -14.

### Kraftwerk (3 × 3)
- `kraftwerk_{Richtung}_{Stufe 1-6}` und `_schatten`. Grundfläche, Backen und Isolatoren sind bei allen Stufen gleich.
- Darüber `kraftwerk_{Richtung}_vorrat_{1-4}` (Kohle im Bunker) und `kraftwerk_{Richtung}_{Stufe}_last_{0-3}` (Feuer, Fenster, glühende Rohre). 0 heißt angeheizt, aber ohne Last. Ist das Kraftwerk kalt, nichts darüberlegen.
- Kohle kommt an den gespreizten Backen herein, Strom geht an den drei hellen Isolatoren hinaus. Das entspricht `Dir.Opposite()` und `Dir`.
- `rauch_{0-5}`: steigt auf und wird größer. Nur bei Last, mehr Last heißt dichtere Folge. Stufe 5 und 6 haben dazu Dampf. Die Mündungen stehen in `werk.json`.
- `anschluss_{Richtung}` (`anschluss2_`, `anschluss3_`): kurze Leitung vom Isolator zum Kabel. Ursprung ist das Randfeld des Gebäudes. Nur zeichnen, wenn dort ein Kabel liegt, und nach dem Gebäude. Gilt auch für die Stadt.

### Kabel
Drei Typen: `kabel_` Kupfer, `kabel2_` gelb, `kabel3_` rot und dick. Welcher zu sehen ist, sagt `Looks.Cable` aus dem Level von „Bessere Kabel“. Kabel hängen an Böcken über den Bändern (Achse 0,5 Felder hoch) und werden nach Bändern und Ware gezeichnet.

Reihenfolge je Feld: `kabel_bock`, dann für jede verbundene Seite Schatten und Arm. Liegt im Feld ein Band, steht statt des Bocks ein Bügel darüber: `kabel_buegel_EW` oder `kabel_buegel_NS`. Bei höchstens einer Verbindung zuletzt `kabel_stecker`, ab drei `kabel_klemme_schatten` und `kabel_klemme`.

| Zustand | Name | Aussehen |
| --- | --- | --- |
| `Dead` | `kabel_tot_{Seite}` | grau, hängt durch |
| `Idle` | `kabel_spannung_{Seite}` | Farbe des Typs, still |
| `Flowing` bis 1/3 Last | `kabel_wenig_{Seite}_{raus oder rein}_{0-7}` | kurze helle Abschnitte |
| `Flowing` bis 2/3 | `kabel_mittel_…` | längere Abschnitte |
| `Flowing` darüber | `kabel_viel_…` | dichte Folge |
| `Strained` | `kabel_grenze_…` | am hellsten, straff gespannt |

- `raus`, wenn `FlowTo(Seite)` positiv ist, sonst `rein`. Arme ohne Strom (0) an einem Feld unter Spannung bekommen `kabel_spannung`.
- Acht Bilder bewegen das Muster um ein ganzes Feld. Alle Kabel nutzen dieselbe Bildnummer, dann läuft es über die Felder nahtlos.
- Bei `Strained` darf das Kabel weiter um höchstens 2 Einheiten zittern.
- Schatten: `kabel_{zustand}_{Seite}_schatten`, ohne `raus` oder `rein`.

### Kran
- `kran_mast_{1-5}` mit `_schatten` (Zahl = Höhe in Stockwerken), darauf `kran_arm_{0-15}` (Drehung) und an der Spitze `kran_last_{0-2}`. Kopf und Spitzen stehen in `werk.json`.
- Nur an Baustellen, deren Fortschritt gerade wirklich steigt (`WorldView.City.cs`, `Grows`). Ohne Reserve und in der fertigen Stadt steht kein Kran. Wartet eine angefangene Baustelle, bleibt das Gerüst ohne Kran.

### Stadt (7 × 7) und Firmensitz (3 × 3)
- `stadt_boden`, `stadt_anschluss_{Richtung}` mit `_schatten`. Reihenfolge: Boden, N, W, E, Häuser, S.
- `haus_{0-3}_{1-4}`: Haustyp und Stockwerke, mit `_schatten`. Hat das Haus Strom, `haus_…_licht` darüber. Ohne Strom mit Farbe (0,72, 0,76, 0,86) abdunkeln. `grundstueck` ist der leere Platz.
- `geruest_{Haustyp 0-3}_{Stockwerk 1-4}_{0-3}`: Baugerüst, Ursprung wie `haus_*`. Stockwerk ist das, das gerade entsteht, also `Floors(lot) + 1`. Baustufe = `min(3, (int)(BuildingProgress * 4))`. Nach `haus_…` und nach `haus_…_licht` zeichnen. Beim ersten Stockwerk über `grundstueck`, es zeigt Fundament und Rohbauwände. Nur dort gibt es `geruest_{Typ}_1_{Stufe}_schatten`, sonst reicht der Schatten des Hauses.
- `stadt_boden_fertig`: ersetzt `stadt_boden`, gleicher Ursprung, gepflastert bis zum Rand des Grundstücks. `stadt_fertig` mit `_schatten`: Bäume, Hecken und Laternen, ganz zuletzt nach `stadt_anschluss_S`. Beides, sobald alle Stockwerke stehen. Fehlt danach Strom, `stadt_fertig` abdunkeln wie die Häuser, der Boden bleibt.
- `firma` mit `_schatten`. Das leere Schild sitzt oben an der Halle. Rechts vorn ist die Luke mit Tresen und Waage.

### Figur und Gehilfen
- `figur_{steht|geht|hackt}_{leer|halb|voll}_{E|SE|S|SW|W|NW|N|NE}`: Der Füllstand ist die Kohle im Rucksack. `steht` hat keine Nummer, `geht` hängt `_0` bis `_5` an, `hackt` `_0` bis `_3`. Beispiel: `figur_geht_leer_N_3`. Nach oben (`N`, `NE`, `NW`) sieht man die Figur von hinten.
- Schatten: `figur_{steht|geht|hackt}_{Füllstand}_{Richtung}_schatten`, einer je Haltung, ohne Nummer. Beispiel: `figur_geht_leer_N_schatten`. Er zeigt nur, was die Figur wirklich wirft.
- Richtung aus der Bewegung (x nach rechts, y nach unten): `(1,0)=E, (1,1)=SE, (0,1)=S, (-1,1)=SW, (-1,0)=W, (-1,-1)=NW, (0,-1)=N, (1,-1)=NE`. Als Formel: `["E","SE","S","SW","W","NW","N","NE"][((int)Math.Round(Math.Atan2(y, x) / (Math.PI / 4)) + 8) % 8]`. Beim Stehen die letzte Richtung behalten, beim Hacken zum Kohlefeld schauen.
- Schrittfolge: 0 bis 5 der Reihe nach, endlos. Tempo wie bisher. Beim Richtungswechsel die Bildnummer weiterlaufen lassen.
- Die alten Namen mit `R` und `L` gibt es weiter, mit neuem Schatten. Neu bitte die acht Richtungen verwenden.
- Vorschau: `figur-richtungen.png`, bewegt in `figur-animation.gif`.
- `gehilfe_{1-3}_{0-3}`: Stufe und Drehung der Rotoren. Er schwebt, also etwa 20 Einheiten höher zeichnen. `gehilfe_schatten` bleibt am Boden.
- `last_{Name}`: getragene Bauteile, von Hand gesetzt in `tools/bilder/werk/klein.py`, ebenso `dachisolator` (der kleine Isolator auf jedem Gebäude am Mast). Öl, Solar und Lithiumwerke kommen noch aus ihren alten Sätzen.

### Umgebung
- `kohlefeld_{0-7}` mit `_schatten` auf jedes Kohlefeld, Auswahl per Hash.
- `gras_{0-5}`, `stein_{0-2}`, `baum_{0-3}` sind nur Schmuck. Sie blockieren nichts und verschwinden, wo gebaut wird. Bäume sparsam und nicht auf Kohle.
- (Alte Fassung, heute `gelaende.gdshader` mit `erze`: Rot Kohle, Grün Eisen, Blau Kupfer, Alpha Lithium.) `boden.gdshader` auf ein `ColorRect` über die ganze Karte, unter allem anderen. `kohle` ist eine Textur mit einem Texel je Feld (Rot 1 = Kohle), `karte` die Kartengröße in Feldern. Er ersetzt die Rechtecke in `GroundChunk`.

### Wind, Erze, Fabriken
Quelle: `tools/bilder/werk/`, `verarbeitung.js` (Mühle, Öfen), `fabriken.js` (Generator-, Rotorwerk, Montagehalle), `wind.js` (Windräder, Batterie, Masten), `labor.js`, `oel.js` (Tiefpumpe), `kraft2.js`, `bahnhof.js`, gemeinsamer Baukasten `bau.js`. Zellen- und Batteriewerk kommen noch aus `tools/bilder/wind/`, dazu gehört `tools/bilder/wind/einbau_wind.py`. Namen und Reihenfolge der Lagen:
- Fabriken: `{name}_{Richtung}_schatten`, `{name}_{Richtung}`, dann je nach Gebäude `_erz_`, `_kohle_`, `_vorrat_` (Füllstand), `_lauf_` (dreht sich), `_bau_` (Werkstück), `_hof_`, `_hofgross_` (Fertiges), `_kran_`, `_glut_`. `Atlas.WorksArt` lädt, was es gibt.
- Windrad, großes Windrad, Batterie: `{name}_schatten`, `{name}`, `{name}_anschluss_{Seite}_{Feld}`, dazu `_rotor_{0-11}` mit Schatten oder `_stand_{1-6}`. Rotoren erst nach allen Gebäuden derselben Reihe.
- `kraftwerk2_{Richtung}_{Stufe 1-6}` mit `_schatten`, darüber `kraftwerk2_{Richtung}_kohle_{1-4}` und `_staub_{1-4}` (Füllstand der beiden Kammern, für alle Stufen gleich) und je nach Brennstoff `kraftwerk2_{Richtung}_{Stufe}_glut_{1-3}` (Rost) oder `_brenner_{1-3}`, beide mit Fenstern, Rohren und Stromschiene. Welche Stufe zu sehen ist, sagt `Looks.Plant2`. Mündungen der Schornsteine und Kühltürme stehen in `werk.json`.
- Kraftwerk 2 wächst so: 2 Lüfterhaus am Schornstein und Wassertank, 3 zweites Geschoss auf der Halle, Rohrbündel, zweiter Tank, 4 Rauchgasfilter, Stege an den Schornsteinen, Kolonne, 5 Kesselturm aus Stahl über dem Backsteinhaus und ein Kühlturm, 6 hoher Kesselturm in Petrol mit zwei Lichtbändern, zwei Kühltürme, Halle mit zwei Fensterreihen. Nach Süden liegen die Kammern hinten, dort bleibt alles unter ihrer Vorderkante.
- `wasseraufbereitung_{Richtung}` mit `_schatten` und `_lauf_{0-5}` (`aufbereitung.js`): Blasen in den Schaugläsern und die Lampe am Schaltkasten, nur zeichnen, solange sie arbeitet. Die Blasen steigen je Bild einen Bildpunkt. Dunkelblaues Rohr hinein, von Säule zu Säule klareres Wasser, helles Rohr hinaus. `reinwasseranschluss_{Seite}` ist der Flansch am Kraftwerk, wie `wasseranschluss_{Seite}`.
- Rohre gibt es in drei Farben mit denselben Formen: `rohr_` grau, `wasserrohr_` blau, `reinrohr_` hell für aufbereitetes Wasser. Die beiden farbigen entstehen in `einbau.py` aus dem grauen. Brücken: `rohr_bruecke_{unten}{oben}` mit `g` grau, `w` Wasser, `r` aufbereitet, unten läuft es von Ost nach West, der Bogen darüber von Nord nach Süd. Inhalt im Schauglas: `rohr_glas_{5|10}_reinwasser_{1-3}`.
- `gueterbahnhof_{Richtung}`, darüber `_licht` (bekommt Strom), `_kisten_{1-4}` (Lager der Firma), die Ladung, der Zug, `_portal`, `_kran_0`.
- `tiefpumpe_{Richtung}_nick_{0-7}`, `labor` mit `labor_licht`.
- `rechenturm_{1-14}` mit `_schatten` und `_licht` (`wahrzeichen.js`): Funkturm auf der ersten Halle der Rechenstadt, ein Stockwerk je Level ab dem zweiten. Der Schatten liegt auf dem Hallendach, also direkt vor dem Turm zeichnen. Das Licht nur, solange die Stadt hell ist.
- Erze: `{eisen|kupfer|lithium}feld_{0-7}`, `mine_{eisen|kupfer|lithium}_{Richtung}_{0-5}`, Stücke auf dem Band `eisenerz_`, `kupfererz_`, `lithium_`, `stahl_`, `zelle_`, `generator_`, `blatt_`.
- Punkte für Leitungen stehen in `leitungen.json`, in Bildpixeln.

### Umspannwerk und Fernleitung
Quelle des Umspannwerks: `tools/bilder/fernleitung/`, eingesetzt mit `einbau_wind.py` dort. Die Masten zeichnet `tools/bilder/werk/wind.js` mit denselben Haken. Gezeichnet werden sie in `WorldView.Line.cs`.
- `umspannwerk_{Richtung}` mit `_schatten`: Das Portal steht auf der Seite, zu der die Leitung hinausgeht. `umspannwerk_anschluss_{Seite}_{Feld 0-4}`: kurzes Stück vom Isolator zu einem Kabel daneben.
- `fernmast_{0-7}` mit `_schatten`: Mast in acht Drehungen, Bild i trägt die Arme im Winkel i · 22,5° zur Ost-Achse.
- `fernleitung.json`: wo die sechs Seile hängen, in Einheiten ab der linken oberen Ecke der Grundfläche. Beim Mast ist der siebte Punkt die Spitze mit dem Erdseil.

## Stilregeln für alles Neue

- **Größte Schwäche des Stils:** Kleine Hinweise gehen in Pixeln unter. Ein- und Ausgänge sind deshalb mindestens 8 Bildpixel breit und haben den stärksten Hell-Dunkel-Kontrast am Gebäude. Eingänge: helle Backen vor dunkler Öffnung. Ausgang für Kohle: offene Rutsche mit hellen Kanten. Strom: heller Isolator mit Kupferspitze.
- **Blickwinkel:** Man sieht nur Oberseite und Vorderseite. Anschlüsse nach hinten und zur Seite müssen von oben sichtbar sein. Hohe Teile nie davor stellen.
- **Umriss:** 1 Bildpixel, dunkler Ton der eigenen Farbe, kein Schwarz. Obere Kanten im Inneren leicht aufgehellt.
- **Licht:** Sechs Helligkeitsstufen. Schatten kippen ins Blaue, Licht leicht ins Warme. Übergänge nur mit feinem 4 × 4-Punktmuster.
- **Kein Leuchten:** Kein Glow, keine farbigen Lämpchen. Warmes Gelb gehört Fenstern, Orange dem Feuer, Kupfer dem Strom.
- **Bewegung zeigt Betrieb:** Läuft etwas, dreht oder fließt es. Steht es, steht auch das Bild.
- **Kohle ist eckig und massiv:** Ziegel, Beton, Stahl, dicke Kanten.

| Material | Grundfarbe |
| --- | --- |
| Wiese | `#66735c` |
| Beton | `#8f928f`, dunkel `#73777a` |
| Stahl | `#7d8a94`, dunkel `#49535e` |
| Ziegel | `#84574f` |
| Gerüst der Mine | `#a4834c` |
| Turbinendach | `#587080` |
| Kohle | `#262a33` |
| Bandgummi | `#51555b`, heller als die Kohle, damit sie sich abhebt |
| Kabel | `#a66a47` |
| Kupferteile | `#99694f` |
| Fenster mit Licht, ohne Licht | `#f0c878`, `#2f3b4a` |
| Dächer | `#765250`, `#515a62`, `#655a55` |
| Jacke, Helm der Figur | `#b58447`, `#d2b365` |

### Farben des neuen Stils (seit Januar 2027)

Nach Veiths Vorlagen. Alle Werte stehen in `tools/bilder/werk/styles.js` (`NEU`) und `tools/bilder/werk/kraftwerk.js` (`FARBEN`). Die Tabelle oben gilt für die Sätze, die noch nicht neu gezeichnet sind: Öl außer der Tiefpumpe, Solar, Zellen- und Batteriewerk, Umspannwerk, die großen Stadthäuser.

- Flächen ruhig und dunkel in Stahlgrau mit grünem Stich, Außenkante fast schwarz, Oberkante hell.
- Orange mit goldener Kante für alles, was trägt oder sich bewegt: Träger, Gurte, Räder, Kräne. Petrol für Sockel von Maschinen. Backstein für Kraftwerk und Kessel.
- Isolatoren hellblau mit orangem Kopf, Eingänge helle Backen vor dunkler Öffnung, Rutschen am Ausgang mit einer goldenen Kante.
- Kleines Windrad mit orangen Spitzen, großes mit petrolfarbenen.
- Ware, Glut, Licht und alles Bewegte immer als eigene Lage, das Grundbild ist leer und aus.

## Abweichung vom Stilbild

Im Stilbild hingen die Kabel an Masten. Im Spiel laufen sie Feld für Feld auf niedrigen Böcken, über einem Band auf einem Bügel und über einer Bandbrücke noch höher. Bänder liegen immer darunter.

## Bilder neu erzeugen

In `tools/bilder/gebaeude/`: `npm i`, Ordner `out` anlegen, dann `bash kit.sh`. Die übrigen Sätze stehen in `tools/bilder/LIESMICH.md`. Braucht Node, Playwright mit Chrome und Python mit Pillow und NumPy. Dauert etwa 30 Sekunden. Formen stehen in `kit.js`, `kit2.js` und `kit3.js`, Farben in `styles.js` (Block C), Licht und Umriss in `comp.glsl.js`.
