# Land, Kontinent, Planet: wer baut was, und wie es zusammenpasst

Entwurf: https://claude.ai/artifact/VwB5za6TKhMS5BUritKY3n.

## Dateien
| Bereich | Eigene Dateien | Thread |
| --- | --- | --- |
| S1 Rechenkern, S5 Forschung je Ebene | `sim/Realm/*` außer den unten genannten | Spiel bis zum Planeten ausbauen |
| S2 Karten, Kugel, Zoom | `game/Realm*.cs`, `game/pixel/realm*`, `game/pixel/ebenen/` | Karten von Land bis Weltkugel zeichnen |
| S3 Bedienung auf der Karte | `game/Board*.cs` (Fenster, Leisten, Schilder) | Spiel bis zum Planeten ausbauen, Entwurf vom UI-Thread |
| S4 Abschluss und Wechsel der Region | `sim/Realm/Regions.cs`, `sim/Realm/RegionWorth.cs`, `sim/Realm/RegionSurvey.cs`, `sim/Export.cs`, `game/Region*.cs`, `game/Hud.Regions.cs`, `game/Main.Travel.cs`, `game/WorldView.Line.cs` | S4 |
| S6 Konkurrenten und Ansehen | `sim/Realm/Rivals.cs`, `sim/Realm/RivalTable.cs`, `sim/Realm/Standing.cs`, `sim/Realm/Factions.cs`, `game/Rivals*.cs`, `game/Standing*.cs` | S6 |
| S7 neue Energien in der Fabrik | `sim/Energies/*`, `game/Energies*.cs` | S7 |
| S8 Güterbahnhof, die Fabrik liefert Teile | `sim/Freight.cs`, `sim/FreightDepot.cs`, `game/Freight*.cs` | S8 |
| S2 und S3 im echten Spiel | `game/Main.Realm.cs` (Zoom, S2), `game/Hud.Realm.cs` (Leisten, S3) | beide |

Gemeinsame Dateien (Main, Hud, Save, World, Commands, Entities, Research, Atlas, Catalog): nur wenige Anschlusszeilen, je Bereich in einem eigenen Commit. Sonst eigene `partial`-Dateien.

## Nummern (stehen im Spielstand oder in Befehlen, nie umnummerieren)
| Liste | Wind | S4 | S7 |
| --- | --- | --- | --- |
| `EntityKind` | bis 18 | 19 `GridStation`, 20 `GridTower` | 22 bis 40 (21 ist `Freight` von S8), vergeben sind schon 41 Splitter und 42 Bandbrücke |
| `ItemType` | bis 9 | – | ab 10 |
| `Terrain` | bis `Lithium` | – | dahinter |
| `Tech` | bis Wind | – | dahinter |

Ohne Lücken, weil einige Felder so lang sind wie die Liste. Zahlen bitte ausdrücklich hinschreiben (`Splitter = 41`), dann passt es beim Zusammenführen in jeder Reihenfolge.
`CommandType` steht in keinem Spielstand: 18 bis 28 Ebenen, ab 40 S4, ab 60 S6, ab 80 S7 (81 Bereich abreißen).
`Tech` der Fabrik bleibt für die Region. Land, Kontinent und Planet haben eine eigene Liste `RealmTech` (S5).

## Spielstand
`SaveGame.Data` bekommt je Bereich genau ein neues, freiwilliges Feld am Ende, Inhalt in einem eigenen `record` in der eigenen Datei: `Realm`, `Regions` (S4), `Rivals` (S6), `Energies` (S7), `Freight` (S8), `Junctions` (Splitter und Bandbrücken). Jedes neue Feld gehört in `Regions.Merge` zur Region oder zur Firma, der Test „regionen“ erinnert daran.

Mehrere Regionen (S4): Es rechnet immer nur eine Region als `World`, die anderen ruhen gepackt in `World.Regions.Idle` (Ort, Biom, Stand, Einnahmen am Tag, gepackter Spielstand). Eine ruhende Region wächst nicht, verdient und forscht aber wie im Schnitt ihres letzten Tages, höchstens so viel, wie dort noch steht (`World.DayLimit` in `sim/Realm/RegionWorth.cs`). Dasselbe gilt für Teile aus dem Güterbahnhof (`World.MakesPerMinute`, `Depot.Limit`). Auch das Ansehen zählt den Strom ihres ganzen letzten Tages (`Regions.DayMix`), nicht den im Augenblick der Abreise, und ein Bauplan zählt dort wie die eigene Region im selben Klima (`Standing.CopyMix`). Eine neue Stromquelle sagt dafür in `Source.DayKw`, was sie im Schnitt eines Tages allein schafft (Speicher geben nur zurück, also 0). Vorräte, aus denen mehrere Netze schöpfen, wie Kohle, das Öl einer Leitung oder die Hitze eines Turms, kommen in `DayLimit` als gemeinsamer Topf dazu, gerechnet über den ganzen Tag. Speicher mit denselben Türmen haben dieselbe Nummer in `Store.Pot`, so rechnet der Tagesplan (`DayPlan`) sie zusammen. `CommandType.Travel` mit dem Ort packt die jetzige ein und legt die neue Welt in `World.Successor`. Was reist und was bleibt, steht nur in `Regions.Merge`: Geld, Upgrades, Forschung, Gehilfen und Baupläne gehören der Firma, alles Gebaute der Region.

Beschädigte Spielstände: `sim/SaveCheck.cs` lehnt beim Laden ab, was das Spiel später abstürzen oder hängen ließe (Plätze, Stufen, Arten, Zahl der Städte). Es darf nie etwas ablehnen, was das Spiel selbst schreibt, Gehilfen dürfen zum Beispiel neben der Karte schweben. Neue Felder mit Plätzen, Nummern oder Stufen bekommen dort eine Zeile. `tests ganzes 1 kaputt [STAND]` macht jede Stelle eines Spielstands auf zwölf Arten kaputt, außer den Brettern (`Realm.Boards`) und den Firmen (`Rivals`). Die prüft `tests robust`.

Alles zusammen: `tests ganzes [Runden] [spiel|kaputt|tempo|dateien|land]` (`tests/WholeGameTests.cs`, `land` läuft nur, wenn man es nennt) spielt echte Regionen mit drei Ebenen darüber, prüft nach jedem Abschnitt Laden, Geld, Teile und Strom, dazu Tempo und alles, was auf Windows anders ist.

## Schnittstellen des Rechenkerns
- `World.Realm` ist immer da, `Realm[Layer]` ist das Brett oder null. `Realm.MapOf(Layer)` gibt die Karte auch vor dem Freischalten (Nebel, Umrisse). `BoardMap.FrameIn(obere)` sagt, wo die Karte in der nächstgrößeren liegt.
- Karte: `BoardMap` (Boden, Fluss mit Richtung, Relief, Besitz, Vorkommen, Orte). Wetter: `Weather` (Wind, Wolken, Sonne, Starkwind, Gezeiten, Sonnensturm), hängt nur an Seed, Ort und Tick.
- Brett: `Stations`, `Lines` (Flow, Limit, EveningFlow), `Places` (Level, DemandMw, SuppliedMw, Limit), `Changes` zählt Umbauten. `Why`, `MeanPercent`, `Quote` sagen, ob, wie gut und wie teuer etwas an einem Feld ist. `Outlook` für den nächsten Tag.
- Befehle: `World.Do(CommandType.BoardBuild, feld, werk, c: ebene)`, alle in `Realm.Do`.
- S4 setzt: `Realm.RegionDone`, `Realm.FactoryMw` (wird zum Angebot von Ort 0) und an jedem Ort mit eigener Fabrik `Place.Own`, `Place.OfferMw`, `Place.Size`. Der Rechenkern setzt `Place.TakenMw`. Eigene Orte haben auf der Karte Bedarf 0, bei voller Größe gibt es ihr Klima als Bauplan.
- S6 setzt je Sekunde vor `Board.Step`: `Place.RivalPermille`, `Place.PricePercent`, `Place.GrowthPercent`. Aufruf aus `Realm.Step` über `partial void BeforeStep(Board b)`, umgesetzt in `Rivals.cs`.
- Karte und Bedienung treffen sich nur in `game/IBoardMap.cs`. `RealmView` (S2) setzt es um, `Board*.cs` (S3) benutzt es.
- `Board.Outlook(schritte, exam)` ist die Vorschau auf den nächsten Tag (`sim/Realm/BoardOutlook.cs`). Sie rechnet Wetter, Speicher, Leitungen, Wachstum und Kundenwechsel in 40 groben Punkten durch, `Jam` ist der Teil von `Missing`, der nur an Leitungen scheitert. Auf dem Kontinent fehlt in der Prüfung an jedem Punkt die Fernleitung, deren Ausfall am meisten schadet. Wie oft sie recht hat, misst `ebenen 3 Preview` (`VORSCHAU=ordner` nimmt eigene Stände).
- Der dunkle Streifen der Vorschau kommt aus `Board.NightAhead(ticks)`: Ist es dann am Heimatort Nacht? Das entscheidet allein `Weather.IsNight`, also dieselbe Sonne wie für die Solarfelder. Auf dem Planeten sind die Nächte im Winter länger, feste Uhrzeiten stimmen dort nicht. Prüfen: `tests ebenenfunde`.
- `PlaceLimit.FullLine` heißt „Leitung ist zu voll“, `ExamWorst` und `ExamGapMw` sagen, woran die letzte Prüfung lag. `Board.CanStartExam` sagt, ob sie sich starten lässt. War sie schon einmal bereit (`Board.ExamKnown`), bleibt sie in der Vorschau stehen und nennt den Grund, wenn wieder ein Ort offen ist. Ob man nur warten muss, sagt `Rivals.Grows`.
- Ist die letzte Prüfung bestanden, wartet die Schrift mit `Realm.EndingDue`, bis man den Planeten vor sich hat, auch über das Speichern hinweg. `BoardOpening` meldet sie mit `BoardExam` und B 1 als gesehen, B 0 beginnt eine Prüfung. Stände ohne das Feld `EndingSeen`, in denen die Prüfung schon bestanden ist, zeigen die Schrift einmal nach.
- `Line.Far` ist eine Fernleitung: alles außer kurzen Kabeln im Gebiet eines Orts nah am Ort. Nur die fallen in der Belastungsprobe aus, immer die, die seit dem letzten Ausfall am meisten trug und noch nicht dran war. Der Ausfall hängt an den beiden Feldern, nicht am Objekt.
- `Board.LinesTo` zählt für Industriegebiete nur Leitungen, die jede für sich zu einem Kraftwerk führen (`Fed`), tote Enden nicht.
- `Realm.Owed` sind Kosten, für die kein Geld da war. Sie gehen von den nächsten Einnahmen ab, höchstens die Hälfte davon.
- Alles Geld der Landkarten läuft über `Realm.Take`: Bauen und Abreißen (`Pay`, `Refund`), Einnahmen und Betrieb (`Settle`), Kampagnen und Firmen (`Book`). Die Summe steht in `Realm.Balance` und im Verlauf als Kurve `geld.landkarten`. `World.Money` dort nie direkt ändern, sonst gehen die Zeilen im Reiter Geld nicht auf (`History.MoneyLines`). Kennt ein Stand die Kurve noch nicht, rechnet `History.FillMaps` sie beim Laden aus dem Kontostand nach. Deshalb lädt der Verlauf zuletzt. Prüfen: `tests anzeige`.
- Die Karte einer geöffneten Ebene steht im Spielstand (`BoardData.Map`), ihre Vorkommen in `BoardData.Fields`. Änderungen am `BoardGenerator` gelten nur für Ebenen, die noch zu sind. Auf neuen Karten bleiben zwischen einem Öl- und einem Gasfeld mindestens zwei Zellen frei. Fehlt einem geladenen Planeten eine der vier Ortsarten, bliebe ein Forschungszweig für immer zu. `Board.AddMissingType` gibt sie dann dem am wenigsten gewachsenen Ort, dessen Art es zweimal gibt, alles andere an ihm bleibt. Prüfen: `tests ebenenfunde`.

## Bedienung (S3)
- `game/BoardUi.cs` ist ein Control über der Karte: gemeinsamer Zustand (Ebene, Werk in der Hand, Angeklicktes) und Eingaben. Die Teile sind `BoardPart`: Leiste, Hand, Ebenen-Knöpfe, Geld, Vorschau, Schilder, Tafel, Übergang. Sie kennen sich nur über `BoardUi`.
- Eingaben zuerst an `BoardUi.Handle(ev)`. Liefert es falsch, darf die Karte ziehen und zoomen, außer mit dem Mausrad über einem Kasten.
- Fenster anderer Bereiche (Verträge, Ansehen, Forschung) liegen darüber und melden ihre Kästen über `BoardUi.Others`.
- Im Spiel hängt alles an `game/Main.Board.cs`: `BoardUi` liegt in einer eigenen Schicht über den Karten und unter dem `Hud`. Sie bleibt beim Reisen dieselbe und fragt die Welt jedes Mal neu ab. Liegt ein großes Fenster darüber (`Hud.WindowOpen`), bekommt sie keine Eingaben.
- `Hud.Realm.cs` blendet auf den Karten alles aus, was zur Fabrik gehört. `Hud.Say(text)` zeigt dort kurze Meldungen und PAUSE oben in der Mitte.
- Preise immer über `Realm.PriceAfterParts(...).Cash` zeigen, das zieht die Teile aus dem Firmenlager ab.
- Freie Sicht: `BoardUi.KeepInSight` sagt der Karte mit `Cover`, was die Leisten verdecken, und rückt Angeklicktes einmal mit `LookAt(feld, punkt)` heraus. Beim Schließen bleibt die Karte liegen. Schilder weichen festen Kästen aus, unter kurz Offenem (Tafel, Reihe, große Vorschau) blenden sie nur aus.
- Fehlt Strom nur wegen voller Leitungen (`Ahead.Jam`), sagt die Vorschau „stecken fest“ statt „es fehlen“ (`ForecastDay.Jammed`). Meint sie, es reicht, und kommt gerade trotzdem weniger an, sagt sie das auch (`ForecastDay.Stuck`). Hätte ein anderes, nicht verbundenes Netz genug übrig (`Ahead.Apart`, am Ort `Board.OtherNetHelps`), sagt sie das zuerst, denn dickere Leitungen im eigenen Netz helfen dann kaum.
- Ausprobieren ohne Fabrik: `game/board_probe.tscn` mit einem Spielstand aus `/mnt/project-files/ebenen/staende/`, Schritte stehen oben in `game/BoardProbe.cs`.
- Prüfen im echten Spiel: `--laden=STAND --playtest=land,ORDNER` spielt die oberste offene Ebene mit Maus und Tastatur durch und macht Bilder. Dafür braucht es Stände mit echter Fabrik, sie liegen in `/mnt/project-files/ebenen/staende/echt/`. `--sichern=DATEI` schreibt den Stand eines Prüflaufs.

## Forschung je Ebene (S5)
- `sim/Realm/RealmResearch.cs`: `RealmTree.All` ist die Tabelle, je Ebene vier Zweige mit vier Stufen. Im Spielstand steht die `Id` einer Stufe, sie wird nie geändert. Die Nummern von `RealmTech` stehen nur in Befehlen, Neues trotzdem hinten anhängen. Wirkung einer Stufe steht in `Apply`, neue Werke in `Frees`, Ausbaustufen in `Caps` und `LineCap`. Alles wird bei jedem `Equip` ganz neu gesetzt.
- Punkte kommen aus Instituten (`LabMode`: übriger Strom, Vorrang, aus), Proben aus den Orten der Ebene. Auf dem Land kosten die ersten zwei Stufen eines Zweigs nur die halben Punkte, wenn die Fabrik in dieser Richtung schon drei Forschungen hat (`HasHeadStart`). Proben kosten sie gleich viele.
- Wer etwas sperrt, fragt `Board.IsUnlocked(kind)`, `Board.LevelCap(kind)`, `Board.LineCap`. Welche Stufe dafür fehlt, sagt `RealmTree.NeededFor(ebene, kind)`, bei Ausbaustufen `NeededFor(ebene, gruppe, stufe)`, bei Leitungen `NeededForLine(ebene, stufe)`.
- Befehl: `CommandType.BoardResearch`, A Stufe und B 0 erforscht, A Betriebsart und B 1 stellt die Institute um, C Ebene.
- Fenster: `game/ResearchWindow.Realm.cs`, dasselbe Fenster wie für die Fabrik, oben ein Knopf je offener Ebene.
- Prüfen: `tests ebenenforschung`.

## Ganze Spiele
- `tests konkurrenzspiel SEED preis Normal - 3` spielt alle drei Ebenen. `ANFANG=150000,12500,150` davor (Geld, Einnahmen je Minute, MW aus der Fabrik) ist ein normaler Spieler nach seiner ersten Region, ohne Angabe ein reicher.

## Abschluss und Reise (S4)
- Ablauf: alle Städte fertig, dann Umspannwerk und Fernmasten bis zum Kartenrand, dann einen Tag und eine Nacht ohne Ausfall (`World.Finale`, `sim/Export.cs`). Danach `Realm.RegionDone`, der Spieler öffnet das Land selbst über die Zeile oben links oder das Umspannwerk (`Hud.Onward`). Dann fliegt die Kamera hinaus und der Nebel weicht (`BoardOpening`).
- `Hud.OpenRegions(ort)` öffnet das Fenster Regionen mit diesem Ort, ohne Nummer mit dem jetzigen. Die Tafel eines Orts im Land führt dorthin („Selbst bauen“, „Hinfahren“).
- `Main.Travel(ort)` reist mit Vorhang. Vorher fragen: `World.Regions.CanTravel(ort)`. Ein Ort, an dem schon eine Leitung oder ein Bauplan hängt, lässt sich nicht mehr selbst gründen.
- Nach einer Reise sind `Main.Sim`, `Main.View`, `Main.Region` und das `Hud` neu. Was sich die Welt merkt, muss jedes Mal neu fragen oder in `Main.SetUp` entstehen und in `Main.Enter` verschwinden.
- Umsehen ändert nichts: `Place.Own` gilt erst ab dem ersten Gebäude oder Auftrag (`Regions.Claim`) und fällt weg, wenn beim Gehen nichts mehr steht und keine Stadt gewachsen ist (`World.Untouched`, `Board.Release`). Solange man sich nur umsieht (`Board.IsVisited`), endet dort keine Leitung, und es kommt kein Bauplan hin.
- Kunden an einem selbst gebauten Ort: Dein Anteil wächst mit den Städten, die schon gezahlt haben (`Place.Size`, `Rivals.GiveWay`). Bis dahin behalten die Konkurrenten ihre, und `Rivals.SizeBefore` merkt sich, wie groß der Ort vorher war.
- `Place.OfferMw` einer Region, in der man ist, folgt dem, was gerade hinausgehen kann (`World.ExportNowKw`), beim Weggehen zählt der Dauerwert (`ExportOfferKw`).
- Übriger Strom ist immer genau einmal bezahlt: Was das Land von einer ruhenden Region mehr nimmt als am gemessenen Tag, zieht `Regions.WithLand` vom Verkauf an das große Netz ab.
- Mit Sonne nimmt die Fernleitung nur, was die Speicher bis zum Morgen übrig haben (`DayPlan.SpareFlatNow`). Ohne Sonne sind die Speicher für die Flaute da: Das Land bekommt nur ihre obere Hälfte, und übriger Wind füllt sie erst bis dorthin. Heben sie etwas für Verträge auf, bekommt es gar nichts aus ihnen, und übriger Wind füllt sie zuerst ganz (`World.KeepForCalm` in `sim/Export.cs`, erst nach der Abschlussaufgabe). Hängen Ölkraftwerke verschiedener Netze an einer Leitung, bleibt das Öl zuerst für die Städte im Netz ohne Fernleitung (`World.OilForOthers`). Nach der Rückkehr füllt `World.CatchUp` in Netzen mit Sonne die Speicher so, als wäre der Tag dort weitergelaufen. Netze ohne Sonne behalten den Stand vom Weggehen.
- Wer im Land eine neue eigene Region anfängt, muss sie fertig bauen, bevor die Prüfung des Landes (wieder) beginnen kann (`Board.TakeOver`).
- `RegionPicture` zeigt eine beliebige `World` als Bild von oben, auch eine ruhende (`Regions.Look`) oder eine, die es noch nicht gibt (`Regions.PlanOf(ort).Build()`, nebenher rufen).
- Prüfen: `--karte=3,wiese --playtest=abschluss`, mit Bildern `--playtest=abschluss,ORDNER`. Einzelne Stände: `--finale=staedte|leitung|aus|fertig`.

## Konkurrenten und Ansehen (S6)
- `sim/Realm/Standing.cs` + `Factions.cs`: zwölf Gruppen mit Meinung von -100 bis 100. `IsOpen` (ab 10, zu unter 7) gibt Verträge mit ihren Städten oder den halben Vorteil, `IsLoyal` (ab 45, verloren unter 40) den ganzen. Eine Kampagne (`CommandType.Campaign`, A Gruppe, B Stufe 0 bis 3) hebt nur bis 40, also nie bis zur Treue: Verdiente und gekaufte Punkte (`Extra`) stehen getrennt, Treue zählt nur die verdienten. Über mehrere Ebenen zählt jede so viel, wie dort verkauft wird. Der Skandal steht hinter `StandingRules.Scandals`.
- `sim/Realm/Rivals.cs` + `RivalTable.cs`: elf Firmen. Je Ort hat jede einen Anteil der Kunden in Millionsteln, der Rest gehört dem Spieler, sobald seine Leitung dort ankommt. `Rivals.Step` läuft jede Sekunde vor `Board.Step`, Kunden wechseln dabei nur alle zehn Sekunden (`StepSeconds`) und während der Prüfung gar nicht (`IsFrozen`). Preis je Ort: `PlacePrice` (A Ort, B -1/0/1, C Ebene). Kaufen `BuyRival`, Bündnis `Partner`, Zukauf bei Ausfall `Trade`. Verhandelt wird immer auf `HighestOf(firma)`, und beim Kaufen zählen nur Orte, die schon fünf Minuten wirklich Strom haben.
- Baut man an einem Ort selbst eine Region (`Place.Own`), bleiben die Leute dort, die es schon gab (`MarketMw`). Andere Firmen geben nur so viel ab, wie die eigene Region schon versorgt (`OwnShare`, `GiveWay`). Während der Prüfung lässt sich keine Region gründen.
- Prüfung: Orte, in denen eine Firma führt, wachsen nur bis 70 % und zählen dann als erledigt. Dafür braucht `Board.MarketReady` genug Kunden bei Spieler, Partner und gekauften Firmen: `Rivals.AlliedPercent` gegen `Rivals.ExamPercent`. Gestartet wird über `Rivals.StartExam(board)`, das im letzten Augenblick noch einmal nachrechnet.
- Schwierigkeit oben: `RivalRules.PayPercent` ändert, was die Orte zahlen (Leicht 135 %, Schwer 85 %), `RivalRules.ExamPercent`, wie viele Kunden die Prüfung verlangt (50, 60, 65 %). Eigene Regionen zahlen überall gleich.
- Fürs Schild am Ort: `Rivals.LeaderAt(board, place)` (null heißt Spieler), `RivalsArt.SmallSign(info)` in 16 x 16, `RivalsArt.ColorOf(info)`.
- `BoardLive.cs` hält im Spielstand fest, was ein Brett sonst erst nach einer Sekunde wieder wüsste.
- Fenster: `ContractsWindow` mit drei Hauptreitern. `game/StandingPage.cs`, `game/RivalsPage.cs`, gemeinsame Teile in `game/RivalsParts.cs`. `ContractsWindow.Game` liefert die Welt, deshalb läuft das Fenster auch ohne Fabrik: `game/rivals_probe.tscn`.
- Prüfen: `tests konkurrenz [Seeds]` (Regeln, in `MarketEdges.cs` zu jedem alten Fehler eine Prüfung), `tests konkurrenzspiel SEED STIL SCHWIERIGKEIT x EBENEN` (ganze Spiele, Stile preis, kauf, bund, nichts, teuer, alles), `tools/ansehen-pruefen.sh GODOT` (Klicktest).
