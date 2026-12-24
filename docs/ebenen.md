# Land, Kontinent, Planet: wer baut was, und wie es zusammenpasst

Entwurf: https://claude.ai/artifact/VwB5za6TKhMS5BUritKY3n. Führender Zweig: `claude/project-thread-gs81hh`. Eigene Zweige davon abzweigen, hier wird zusammengeführt.

## Dateien
| Bereich | Eigene Dateien | Thread |
| --- | --- | --- |
| S1 Rechenkern, S5 Forschung je Ebene | `sim/Realm/*` außer den unten genannten | Spiel bis zum Planeten ausbauen |
| S2 Karten, Kugel, Zoom | `game/Realm*.cs`, `game/pixel/realm*`, `game/pixel/ebenen/` | Karten von Land bis Weltkugel zeichnen |
| S3 Bedienung auf der Karte | `game/Board*.cs` (Fenster, Leisten, Schilder) | Spiel bis zum Planeten ausbauen, Entwurf vom UI-Thread |
| S4 Abschluss und Wechsel der Region | `sim/Realm/Regions.cs`, `sim/Export.cs`, `game/Regions*.cs` | S4 |
| S6 Konkurrenten und Ansehen | `sim/Realm/Rivals.cs`, `sim/Realm/Standing.cs`, `game/Rivals*.cs`, `game/Standing*.cs` | S6 |
| S7 neue Energien in der Fabrik | `sim/Energies/*`, `game/Energies*.cs` | S7 |

Gemeinsame Dateien (Main, Hud, Save, World, Commands, Entities, Research, Atlas, Catalog): nur wenige Anschlusszeilen, je Bereich in einem eigenen Commit. Sonst eigene `partial`-Dateien.

## Nummern (stehen im Spielstand oder in Befehlen, nie umnummerieren)
| Liste | Belegt | S4 | S6 | S7 |
| --- | --- | --- | --- | --- |
| `EntityKind` | 0 bis 18 (Wind) | 20 bis 24 | – | 30 bis 79 |
| `ItemType` | 0 bis 9 (Wind) | – | – | 20 bis 59 |
| `Terrain` | bis Lithium | – | – | direkt dahinter |
| `Tech` | bis Wind | – | – | 40 bis 79 |
| `CommandType` | 0 bis 28 | 40 bis 59 | 60 bis 79 | 80 bis 99 |

Bitte die Nummern in der Liste ausdrücklich hinschreiben (`Solar = 30`). Achtung: Einige Felder sind so lang wie die Liste (`new int[Enum.GetValues<EntityKind>().Length]`). Mit Lücken muss dort der höchste Wert plus eins stehen, das ändert S7 mit seiner ersten neuen Art.
`Tech` der Fabrik bleibt für die Region. Land, Kontinent und Planet bekommen eine eigene Liste `RealmTech` (S5).

## Spielstand
`SaveGame.Data` bekommt je Bereich genau ein neues, freiwilliges Feld am Ende, Inhalt in einem eigenen `record` in der eigenen Datei: `Realm` (da), `Regions` (S4), `Rivals` (S6), `Energies` (S7).

Mehrere Regionen (S4), Vorschlag: Es rechnet immer nur eine Region als `World`. Die anderen liegen gepackt daneben:
`RegionsData(int Active, RegionData[] Others)` mit `RegionData(int Place, string Packed, int ExportMw, int CleanPercent)`. `Place` ist die Nummer des Orts auf der Landkarte (0 = Heimat), `Packed` ist der Spielstand der Region ohne Realm und Regions, mit GZip gepackt. Beim Wechsel entsteht eine neue `World`; Geld, Upgrades, Forschung, Gehilfen und Baupläne gehen mit, `Realm.MoveTo(neueWelt)` nimmt die Ebenen mit.

## Schnittstellen des Rechenkerns
- `World.Realm` ist immer da, `Realm[Layer]` ist das Brett oder null. `Realm.MapOf(Layer)` gibt die Karte auch vor dem Freischalten (Nebel, Umrisse). `BoardMap.FrameIn(obere)` sagt, wo die Karte in der nächstgrößeren liegt.
- Karte: `BoardMap` (Boden, Fluss mit Richtung, Relief, Besitz, Vorkommen, Orte). Wetter: `Weather` (Wind, Wolken, Sonne, Starkwind, Gezeiten, Sonnensturm), hängt nur an Seed, Ort und Tick.
- Brett: `Stations`, `Lines` (Flow, Limit, EveningFlow), `Places` (Level, DemandMw, SuppliedMw, Limit), `Changes` zählt Umbauten. `Why`, `MeanPercent`, `Quote` sagen, ob, wie gut und wie teuer etwas an einem Feld ist. `Forecast` für den nächsten Tag.
- Befehle: `World.Do(CommandType.BoardBuild, feld, werk, c: ebene)`, alle in `Realm.Do`.
- S4 setzt: `Realm.RegionDone`, `Realm.FactoryMw` (Strom der Heimatfabrik über die Fernleitung), `Place.FactoryMw` (selbst gebaute Fabrik in einer anderen Region). Liest: `Realm.Top.HomeTaken`, `Place.FactoryLoad`.
- S6 setzt je Sekunde vor `Board.Step`: `Place.RivalPermille`, `Place.PricePercent`, `Place.GrowthPercent`. Aufruf aus `Realm.Step`, bitte als `partial void BeforeStep(Board b)`.
