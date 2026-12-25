# Hörproben für ein ruhiges Fabrikspiel

Das Spiel: Factory-/Automation-Spiel über eine Stromfirma, Pixelgrafik schräg von oben wie Factorio (Bild: szene.png). Man spielt es viele Stunden am Stück. Der Look ist zeitlos, clean, gedämpft „wie ein bewölkter Frühlingstag“, ganz leicht bedrückend, keine LED-Optik, nichts Überladenes, kein generischer KI- oder Trailer-Klang (keine Whoosh-Riser, keine Kino-Booms, kein Glitzer, kein Casual-Game-Pling). Alles hat eigenen Charakter.

Design-Regel des Spiels, hier auf Klang übertragen: Was ein Gebäude ist, was es tut und ob es läuft, hört man an seinem Klang selbst, dezent, nie durch Alarmtöne.

Der Mensch, für den das ist, vergleicht drei Klangrichtungen an derselben Szene. Du machst EINE Richtung. Alle drei liefern exakt dieselben Dateien, damit man direkt umschalten kann.

## Technik
- Nur eigene Synthese mit numpy/scipy und `lib.py` (ganz lesen, sie ist kurz). Keine fremden Aufnahmen, nichts herunterladen.
- Dein Code liegt in `klang/<ordner>/machen.py` und erzeugt alles neu mit `python3 <ordner>/machen.py [name ...]` (ohne Namen alles, unter 60 s, gern mit multiprocessing und höchstens 2 Prozessen). Speichern nur mit `lib.save(ordner, name, x, ziel, loop)`. `lib.py`, `ohr.py` und die anderen Ordner nicht ändern. Eigene Hilfen stehen in deiner Datei.
- Messen: `python3 ohr.py <ordner> [name ...]` gibt Maße, die Einschätzung eines Hörmodells („klingt_wie“, AudioSet-Klassen) und `bild_NAME.png` (Spektrogramm). Du kannst nicht hören, also nutze beides wirklich: Bilder ansehen, prüfen, ob das Hörmodell ungefähr das Gemeinte nennt, nachbessern. Das Modell ist ein Hinweis, kein Richter: Bei Ruhigem sagt es gern „Silence“, bei Tonalem „Music“.
- Schleifen MÜSSEN nahtlos sein: nur ringförmige Werkzeuge benutzen (cnoise, cfilter, cenv, cwobble, csine, place, creverb), nie lfilter oder reverb auf die ganze Schleife. Einzelklänge beginnen sofort (keine Stille vorn) und klingen sauber aus.

## Dateien (Name, Länge, Ziel-Lautheit für save)
Schleifen, `loop=True`:
| Name | Länge | Ziel | Was es ist |
| --- | --- | --- | --- |
| tag | 24 s, stereo | -27 | Wiese am bewölkten Tag, von weit oben gesehen: Wind im Gras, wenige ferne Vögel in unregelmäßigen Abständen. Trägt das Spiel, darf nie auffallen |
| nacht | 24 s, stereo | -28 | dieselbe Wiese nachts: ruhiger, dunkler, vereinzelt Grillen oder ein ferner Nachtvogel, kein Dauerzirpen |
| mine | 8 s, mono | -23 | Förderturm mit Seilrad, gelbem Motorhaus, Kohle rutscht über eine Blechrutsche. Das Rad rastet alle 0,6667 s weiter (12 mal, bei 0, 0,667, 1,333 ...), eine Umdrehung hat 6 Rasten (4 s). Etwa alle 1,6 s fällt Kohle (5 mal in 8 s, leicht unregelmäßig und jedes Mal anders) |
| band | 8 s, mono | -29 | Förderband, das ruhig läuft. Sehr zurückhaltend, davon stehen später Hunderte da. Laut Factorio-Entwicklern ist genau das Band der Klang, der Spieler am schnellsten nervt |
| kraftwerk | 8 s, mono | -22 | kleines Kohlekraftwerk: Feuer im Kessel, Dampf, Turbine und Generator. Das Herz der Fabrik, warm und satt, aber auch auf Handylautsprechern noch zu hören (also auch etwas zwischen 200 und 800 Hz) |
| windrad | 8 s, mono | -25 | großes Windrad, ein Blatt geht alle 2,0 s am Turm vorbei, am stärksten genau bei 0,3, 2,3, 4,3 und 6,3 s, dazu leise der Generator |
| leitung | 8 s, mono | -30 | Stromleitung und Trafos: feines Brummen, ganz selten ein winziges Knistern |
| stadt | 24 s, stereo | -27 | kleine Stadt aus der Ferne, die Strom hat: Leben hinter Fenstern, mal eine Tür, ein Wagen, eine ferne Glocke, sparsam |
| hacke | 8 s, mono | -22 | Figur schlägt Kohle: 20 Schläge, genau bei 0,1 + k · 0,4 s. Jeder zweite ist kräftiger und löst ein Stück Kohle. Kein Schlag gleicht dem anderen (Höhe, Stärke, Bröckeln), darf nach einer Minute nicht nerven |

Einzelklänge, `loop=False`, mono:
| Name | Länge | Ziel | Was es ist |
| --- | --- | --- | --- |
| bauen_1, bauen_2, bauen_3 | 0,3 bis 0,8 s | -19 | Gebäude hinstellen: sitzt, wiegt etwas, befriedigend. Drei Varianten derselben Sache, weil man es tausendmal hört |
| abreissen | 0,5 bis 1 s | -20 | Gebäude weg, das Gegenstück zu bauen, nicht strafend |
| geht_nicht | 0,15 bis 0,35 s | -23 | hier kann man nicht bauen: freundliches, dumpfes Nein, kein Fehler-Buzzer |
| klick | 0,03 bis 0,12 s | -26 | Knopf in einer Oberfläche aus genieteten Stahlplatten |
| vertrag | 1 bis 2,2 s | -19 | Stromvertrag mit einer Stadt unterschrieben: ruhige, formale Zufriedenheit |
| stufe | 1,5 bis 3 s | -18 | Eine Stadt steigt ein Level auf, der schönste Moment der ersten Stunde. Stolz, aber nicht laut |
| forschung | 1,5 bis 2,5 s | -19 | Forschung fertig: Neugier, etwas Neues ist offen |
| strom_weg | 2 bis 3,5 s | -18 | Der Strom fällt aus: Alles läuft aus und sinkt ab. Beunruhigt, ohne zu alarmieren, danach fühlt sich die Stille falsch an |
| strom_da | 2 bis 3 s | -18 | Der Strom kommt zurück: Schalter, Anlauf, das Netz steht wieder. Erleichterung |

## Worauf es ankommt
1. **Stundenlang erträglich:** Bei Schleifen wenig zwischen 2 und 5 kHz („scharf_2k_5k“ möglichst unter 15 %, außer dort, wo es das Material verlangt), keine einzelne auffällige Stelle, die man beim zehnten Durchlauf wiedererkennt, keine Pfeiftöne.
2. **Erkennbar:** Man soll blind Mine, Kraftwerk, Windrad und Stadt unterscheiden können. Jedes hat seinen eigenen Platz in Frequenz und Rhythmus. Zusammen (alle Schleifen gleichzeitig) darf nichts matschen.
3. **Körper statt Rauschen:** Synthese klingt schnell nach gefiltertem Rauschen oder nach Spielzeug. Baue Klänge aus Schichten wie ein Sounddesigner: Anschlag, Körper (Teiltöne mit eigener Ausklingzeit, leicht verstimmt), Rest (Staub, Bröckeln, Raum). Kleine Unregelmäßigkeiten in Zeit, Höhe und Stärke, langsame Bewegung in Dauerklängen.
4. **Eine Familie:** Alle Dateien klingen, als kämen sie aus derselben Welt (gleicher Raum, ähnliche Materialien, gleiche Helligkeit).
