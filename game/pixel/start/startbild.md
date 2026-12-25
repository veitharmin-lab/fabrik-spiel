# Startbild einbauen

Stand 24.12.2026, für Version 0.9. Geprüft in einer eigenen Godot-4.8-Szene (gl_compatibility) bei 1600 x 900, 1920 x 1080, 1280 x 720, 2560 x 1080 und 1024 x 768. Nicht geprüft: im Spiel selbst, mit C# und auf einer echten Grafikkarte.

## Dateien

- `startbild.gdshader`: setzt alles zusammen und bewegt Wolken, Rauch, Wasser, Feuer und Fenster.
- `bilder/{wiese,wueste,bergland}_{himmel,wolken,berge,mitte,licht,vorn}.png`: sechs Ebenen je Landschaft, alle 1280 x 600.
- `bilder/karte_{wiese,wueste,bergland,zufall}.png`: 132 x 72, kleine Bilder für die vier Knöpfe, in Originalgröße zeigen.
- `start.gd`: Probeszene in GDScript als Beispiel, mit nachgebautem Fenster.
- `vorschau/`: so soll es aussehen.

## Einbau

1. PNG wie die anderen mit `importer="keep"` laden. Keine Kompression, keine Mipmaps, Alpha nicht verändern: In `mitte` bedeutet Alpha 0,8 Wasser, in `licht` steht im Alpha die Nummer des Fensters.
2. Statt des dunklen `ColorRect` in `StartScreen.cs` ein `ColorRect` über das ganze Fenster legen, mit einem `ShaderMaterial` aus `startbild.gdshader`. Die sechs Bilder als `himmel, wolken, berge, mitte, licht, vorn` setzen.
3. Der Shader rechnet mit der echten Fenstergröße und vergrößert nur ganzzahlig (2-fach bei 900 und 1080 Zeilen, 3-fach bei 1440). Nichts skalieren, nichts ausrichten. Er braucht die volle Fensterfläche.
4. Fenster „Neues Spiel“ links: x = 56, Breite 610 bei 1600 x 900, senkrecht mittig. Rechts davon stehen Figur, Mine, Stadt und Kraftwerk. Der Rand rechts vom Fenster darf bis etwa x = 690 gehen.

## Wechsel beim Draufzeigen

Zwei solche `ColorRect` übereinander. Beim Draufzeigen auf eine Landschaft bekommt das obere deren Bilder, dann `deckung` in etwa 0,4 Sekunden von 0 auf 1 ziehen und danach die Bilder ins untere übernehmen. `TIME` läuft in beiden gleich, Wolken und Rauch springen also nicht. Beim Verlassen bleibt das letzte Bild stehen. Bei „Zufällig“ nichts wechseln. Start mit Wiese.

## Kür

`maus` (Mausposition als -1 bis 1, weich nachgezogen) verschiebt die Ebenen um wenige Bildpunkte gegeneinander. Ohne den Wert steht das Bild ruhig, das ist auch in Ordnung.

## Bekannt

- Bei kleinen Fenstern (1280 x 720, 1024 x 768) ist das Kraftwerk rechts angeschnitten. Das Bild wirkt trotzdem.
- `zeit` nur für Prüfbilder setzen (fester Zeitpunkt), sonst weglassen.
- Ein Spielname fehlt, weil er noch nicht feststeht. Platz dafür ist oben rechts im Himmel.
- Neue Landschaft: Farben in `quelle/farben.json`, Berge in `start.py`, Pflanzen in `start.js`, dann `start.sh`. Die Quelle braucht die Modelle aus `pixelstil/quelle/`.
