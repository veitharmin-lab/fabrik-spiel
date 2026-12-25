# Land, Kontinent, Planet: wer baut was, und wie es zusammenpasst

Entwurf: https://claude.ai/artifact/VwB5za6TKhMS5BUritKY3n. Führender Zweig: `claude/project-thread-gs81hh`. Eigene Zweige davon abzweigen, hier wird zusammengeführt.

## Dateien
| Bereich | Eigene Dateien | Thread |
| --- | --- | --- |
| S1 Rechenkern, S5 Forschung je Ebene | `sim/Realm/*` außer den unten genannten | Spiel bis zum Planeten ausbauen |
| S2 Karten, Kugel, Zoom | `game/Realm*.cs`, `game/pixel/realm*`, `game/pixel/ebenen/` | Karten von Land bis Weltkugel zeichnen |
| S3 Bedienung auf der Karte | `game/Board*.cs` (Fenster, Leisten, Schilder) | Spiel bis zum Planeten ausbauen, Entwurf vom UI-Thread |
| S4 Abschluss und Wechsel der Region | `sim/Realm/Regions.cs`, `sim/Export.cs`, `game/Region*.cs` (neu: `RegionsWindow`, `RegionPicture`), `game/Hud.Regions.cs`, `game/Main.Travel.cs`, `game/WorldView.Line.cs` | S4 |
| S6 Konkurrenten und Ansehen | `sim/Realm/Rivals.cs`, `sim/Realm/Standing.cs`, `game/Rivals*.cs`, `game/Standing*.cs` | S6 |
| S7 neue Energien in der Fabrik | `sim/Energies/*`, `game/Energies*.cs` | S7 |
| S8 Güterbahnhof, die Fabrik liefert Teile | `sim/Freight.cs`, `game/Freight*.cs` | S8 |
| S2 und S3 im echten Spiel | `game/Main.Realm.cs` (Zoom, S2), `game/Hud.Realm.cs` (Leisten, S3) | beide |

Gemeinsame Dateien (Main, Hud, Save, World, Commands, Entities, Research, Atlas, Catalog): nur wenige Anschlusszeilen, je Bereich in einem eigenen Commit. Sonst eigene `partial`-Dateien.

## Nummern (stehen im Spielstand oder in Befehlen, nie umnummerieren)
| Liste | Wind | S4 | S7 |
| --- | --- | --- | --- |
| `EntityKind` | bis 18 | 19 `GridStation`, 20 `GridTower` | ab 22 (21 ist `Freight` von S8) |
| `ItemType` | bis 9 | – | ab 10 |
| `Terrain` | bis `Lithium` | – | dahinter |
| `Tech` | bis Wind | – | dahinter |

Ohne Lücken, weil einige Felder so lang sind wie die Liste. Zahlen bitte ausdrücklich hinschreiben (`Solar = 21`), dann passt es beim Zusammenführen in jeder Reihenfolge.
`CommandType` steht in keinem Spielstand: 18 bis 28 Ebenen, ab 40 S4, ab 60 S6, ab 80 S7.
`Tech` der Fabrik bleibt für die Region. Land, Kontinent und Planet bekommen eine eigene Liste `RealmTech` (S5).

## Spielstand
`SaveGame.Data` bekommt je Bereich genau ein neues, freiwilliges Feld am Ende, Inhalt in einem eigenen `record` in der eigenen Datei: `Realm` (da), `Regions` (S4), `Rivals` (S6), `Energies` (S7), `Freight` (S8). Jedes neue Feld gehört in `Regions.Merge` zur Region oder zur Firma, der Test „regionen“ erinnert daran.

Mehrere Regionen (S4): Es rechnet immer nur eine Region als `World`, die anderen ruhen gepackt in `World.Regions.Idle` (Ort, Biom, Stand, Einnahmen am Tag, gepackter Spielstand). Eine ruhende Region wächst nicht, verdient und forscht aber wie im Schnitt ihres letzten Tages, höchstens so viel, wie dort noch steht (`World.DayLimit` in `sim/Realm/RegionWorth.cs`). Eine neue Stromquelle sagt dafür in `Source.DayKw`, was sie im Schnitt eines Tages allein schafft. `CommandType.Travel` mit dem Ort packt die jetzige ein und legt die neue Welt in `World.Successor`. Was reist und was bleibt, steht nur in `Regions.Merge`: Geld, Upgrades, Forschung, Gehilfen und Baupläne gehören der Firma, alles Gebaute der Region.

## Schnittstellen des Rechenkerns
- `World.Realm` ist immer da, `Realm[Layer]` ist das Brett oder null. `Realm.MapOf(Layer)` gibt die Karte auch vor dem Freischalten (Nebel, Umrisse). `BoardMap.FrameIn(obere)` sagt, wo die Karte in der nächstgrößeren liegt.
- Karte: `BoardMap` (Boden, Fluss mit Richtung, Relief, Besitz, Vorkommen, Orte). Wetter: `Weather` (Wind, Wolken, Sonne, Starkwind, Gezeiten, Sonnensturm), hängt nur an Seed, Ort und Tick.
- Brett: `Stations`, `Lines` (Flow, Limit, EveningFlow), `Places` (Level, DemandMw, SuppliedMw, Limit), `Changes` zählt Umbauten. `Why`, `MeanPercent`, `Quote` sagen, ob, wie gut und wie teuer etwas an einem Feld ist. `Forecast` für den nächsten Tag.
- Befehle: `World.Do(CommandType.BoardBuild, feld, werk, c: ebene)`, alle in `Realm.Do`.
- S4 setzt: `Realm.RegionDone`, `Realm.FactoryMw` (wird zum Angebot von Ort 0) und an jedem Ort mit eigener Fabrik `Place.Own`, `Place.OfferMw`, `Place.Size`. Der Rechenkern setzt `Place.TakenMw`. Eigene Orte haben auf der Karte Bedarf 0, bei voller Größe gibt es ihr Klima als Bauplan.
- S6 setzt je Sekunde vor `Board.Step`: `Place.RivalPermille`, `Place.PricePercent`, `Place.GrowthPercent`. Aufruf aus `Realm.Step`, bitte als `partial void BeforeStep(Board b)`.
- Karte und Bedienung treffen sich nur in `game/IBoardMap.cs`. `RealmView` (S2) setzt es um, `Board*.cs` (S3) benutzt es.
- `Board.Outlook(schritte, exam)` ist die Vorschau auf den nächsten Tag (`sim/Realm/BoardOutlook.cs`). Sie rechnet Wetter, Speicher, Leitungen, Wachstum und Kundenwechsel in 40 groben Punkten durch, `Jam` ist der Teil von `Missing`, der nur an Leitungen scheitert. Auf dem Kontinent fehlt in der Prüfung an jedem Punkt die Fernleitung, deren Ausfall am meisten schadet. Wie oft sie recht hat, misst `ebenen 3 Preview` (`VORSCHAU=ordner` nimmt eigene Stände).
- `PlaceLimit.FullLine` heißt „Leitung ist zu voll“, `ExamWorst` und `ExamGapMw` sagen, woran die letzte Prüfung lag. `Board.CanStartExam` sagt, ob sie sich starten lässt.
- `Line.Far` ist eine Fernleitung: alles außer kurzen Kabeln im Gebiet eines Orts nah am Ort. Nur die fallen in der Belastungsprobe aus, immer die, die seit dem letzten Ausfall am meisten trug und noch nicht dran war. Der Ausfall hängt an den beiden Feldern, nicht am Objekt.
- `Board.LinesTo` zählt für Industriegebiete nur Leitungen, die jede für sich zu einem Kraftwerk führen (`Fed`), tote Enden nicht.
- `Realm.Owed` sind Kosten, für die kein Geld da war. Sie gehen von den nächsten Einnahmen ab, höchstens die Hälfte davon.

## Bedienung (S3)
- `game/BoardUi.cs` ist ein Control über der Karte: gemeinsamer Zustand (Ebene, Werk in der Hand, Angeklicktes) und Eingaben. Die Teile sind `BoardPart`: Leiste, Hand, Ebenen-Knöpfe, Geld, Vorschau, Schilder, Tafel, Übergang. Sie kennen sich nur über `BoardUi`.
- Eingaben zuerst an `BoardUi.Handle(ev)`. Liefert es falsch, darf die Karte ziehen und zoomen.
- Fenster anderer Bereiche (Verträge, Ansehen, Forschung) liegen darüber und melden ihre Kästen über `BoardUi.Others`.
- Ausprobieren ohne Fabrik: `game/board_probe.tscn` mit einem Spielstand aus `/mnt/project-files/ebenen/staende/`, Schritte stehen oben in `game/BoardProbe.cs`.

## Abschluss und Reise (S4)
- Ablauf: alle Städte fertig, dann Umspannwerk und Fernmasten bis zum Kartenrand, dann einen Tag und eine Nacht ohne Ausfall (`World.Finale`, `sim/Export.cs`). Danach `Realm.RegionDone`, der Spieler öffnet das Land selbst über die Zeile oben links oder das Umspannwerk (`Hud.Onward`). Fliegt die Karte künftig dorthin, gehört der Aufruf in `Hud.Onward`.
- `Hud.OpenRegions(ort)` öffnet das Fenster Regionen mit diesem Ort, ohne Nummer mit dem jetzigen. Gedacht für einen Knopf „Region ansehen“ an der Tafel eines Orts im Land.
- `Main.Travel(ort)` reist mit Vorhang. Vorher fragen: `World.Regions.CanTravel(ort)`. Ein Ort, an dem schon eine Leitung oder ein Bauplan hängt, lässt sich nicht mehr selbst gründen.
- Nach einer Reise sind `Main.Sim`, `Main.View`, `Main.Region` und das `Hud` neu. Was sich die Welt merkt, muss jedes Mal neu fragen oder in `Main.SetUp` entstehen und in `Main.Enter` verschwinden.
- Umsehen ändert nichts: `Place.Own` gilt erst ab dem ersten Gebäude oder Auftrag (`Regions.Claim`) und fällt weg, wenn beim Gehen nichts mehr steht (`Board.Release`). Wo man gerade ist, lässt sich kein Bauplan anlegen (`Realm.Do`).
- `Place.OfferMw` einer Region, in der man ist, folgt dem, was gerade hinausgehen kann (`World.ExportNowKw`), beim Weggehen zählt der Dauerwert (`ExportOfferKw`).
- `RegionPicture` zeigt eine beliebige `World` als Bild von oben, auch eine ruhende (`Regions.Look`) oder eine, die es noch nicht gibt (`Regions.PlanOf(ort).Build()`, nebenher rufen).
- Prüfen: `--karte=3,wiese --playtest=abschluss`, mit Bildern `--playtest=abschluss,ORDNER`. Einzelne Stände: `--finale=staedte|leitung|aus|fertig`.

## Konkurrenten und Ansehen (S6)
- `sim/Realm/Standing.cs` + `Factions.cs`: zwölf Gruppen mit Meinung von -100 bis 100. `IsOpen` (ab 10, zu unter 7) gibt Verträge mit ihren Städten oder den halben Vorteil, `IsLoyal` (ab 45, verloren unter 40) den ganzen. Eine Kampagne (`CommandType.Campaign`, A Gruppe, B Stufe 0 bis 3) hebt nur bis 40, also nie bis zur Treue: Verdiente und gekaufte Punkte (`Extra`) stehen getrennt, Treue zählt nur die verdienten. Über mehrere Ebenen zählt jede so viel, wie dort verkauft wird. Der Skandal steht hinter `StandingRules.Scandals`.
- `sim/Realm/Rivals.cs` + `RivalTable.cs`: elf Firmen. Je Ort hat jede einen Anteil der Kunden in Millionsteln, der Rest gehört dem Spieler, sobald seine Leitung dort ankommt. Gerechnet wird einmal je Sekunde vor `Board.Step`. Preis je Ort: `PlacePrice` (A Ort, B -1/0/1, C Ebene). Kaufen `BuyRival`, Bündnis `Partner`, Zukauf bei Ausfall `Trade`. Verhandelt wird immer auf `HighestOf(firma)`, und beim Kaufen zählen nur Orte, die schon fünf Minuten wirklich Strom haben.
- Baut man an einem Ort selbst eine Region (`Place.Own`), bleiben die Leute dort, die es schon gab (`MarketMw`). Andere Firmen geben nur so viel ab, wie die eigene Region schon versorgt (`OwnShare`, `GiveWay`). Während der Prüfung lässt sich keine Region gründen.
- Prüfung: Orte, in denen eine Firma führt, wachsen nur bis 70 % und zählen dann als erledigt. Dafür braucht `Board.MarketReady` genug Kunden bei Spieler, Partner und gekauften Firmen: `Rivals.AlliedPercent` gegen `Rivals.ExamPercent`. Gestartet wird über `Rivals.StartExam(board)`, das im letzten Augenblick noch einmal nachrechnet.
- Fürs Schild am Ort: `Rivals.LeaderAt(board, place)` (null heißt Spieler), `RivalsArt.SmallSign(info)` in 16 x 16, `RivalsArt.ColorOf(info)`.
- `BoardLive.cs` hält im Spielstand fest, was ein Brett sonst erst nach einer Sekunde wieder wüsste.
- Fenster: `ContractsWindow` mit drei Hauptreitern. `game/StandingPage.cs`, `game/RivalsPage.cs`, gemeinsame Teile in `game/RivalsParts.cs`. `ContractsWindow.Game` liefert die Welt, deshalb läuft das Fenster auch ohne Fabrik: `game/rivals_probe.tscn`.
- Prüfen: `tests konkurrenz [Seeds]` (Regeln, in `MarketEdges.cs` zu jedem alten Fehler eine Prüfung), `tests konkurrenzspiel SEED STIL SCHWIERIGKEIT x EBENEN` (ganze Spiele, Stile preis, kauf, bund, nichts, teuer, alles), `tools/ansehen-pruefen.sh GODOT` (Klicktest).
