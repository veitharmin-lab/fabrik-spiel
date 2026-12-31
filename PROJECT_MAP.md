# Projektlandkarte

Wo man für eine Aufgabe anfängt. Eine Zeile lesen, dort einsteigen, am Code prüfen, dann erst weiter suchen.
Namen hinter einer Datei stehen in genau dieser Datei: `grep -n "TryPlace(" sim/World.cs`, dann nur diesen Abschnitt lesen. Die großen Dateien (`World`, `Power`, `Hud.Details`, `BoardStep`, `DevTools`) nie am Stück laden.
Stimmt eine Zeile nicht, wird sie in derselben Änderung berichtigt. Prüfen: `python3 tools/karte-pruefen.py`.

**Aufbau:** `sim/` rechnet das Spiel (ohne Godot, feste Schritte, gleiche Befehle ergeben genau das gleiche Spiel). `game/` zeigt es an und ändert es nur über Befehle (`World.Do`). `tests/` prüft `sim/` in der Konsole. `maptool/` malt und prüft Karten.
**Nachlesen:** Regeln und Schnittstellen der Fabrik in [docs/fabrik.md](docs/fabrik.md), von Land, Kontinent und Planet in [docs/ebenen.md](docs/ebenen.md), Kartengenerator in [maptool/LIESMICH.md](maptool/LIESMICH.md), Bilder in [game/pixel/pixelstil.md](game/pixel/pixelstil.md).
**Einrichten:** `tools/einrichten.sh` (dotnet, ohne Fenster), `tools/einrichten.sh godot` (dazu Godot und ein unsichtbarer Bildschirm).

## Fabrik und Region

| Aufgabe oder Symptom | Einstieg | Hängt zusammen mit | Test |
| --- | --- | --- | --- |
| Bauen geht nicht, falscher Platz, Abreißen, Erstattung | [World.cs](sim/World.cs) `CanPlace` `Fits` `TryPlace` `Remove` | Der Spieler baut über Aufträge: [Crew.cs](sim/Crew.cs) `TryPlan` `FitsPlan` `TryPlanRemove`. Rohre [Pipes.cs](sim/Energies/Pipes.cs) `Clash`. Hinweis am Mauszeiger [Hud.cs](game/Hud.cs) `PreviewTip`, [Energies.Oil.Texts.cs](game/Energies.Oil.Texts.cs) `WhyNot` | `tests logic` |
| Preis, Teuerung, Upgrades | [World.cs](sim/World.cs) `PriceOf` `CostOf` `TryBuy` | [Hud.Upgrades.cs](game/Hud.Upgrades.cs) | `tests logic` |
| Geld in der Region: Stromerlös, Verkauf von Übrigem, Bonus je Stadt-Level | [Power.cs](sim/Power.cs) `StepPower` `FindOutlets`, [City.cs](sim/City.cs) `TakeLevelBonus` | [Overview.cs](game/Overview.cs) | `tests logic`, Tempo ausrechnen `tests balance` |
| Förderband, Mine, Ausgänge | [Entities.cs](sim/Entities.cs) `Belt` `Miner` `Advance`, Reihenfolge [World.cs](sim/World.cs) `Rebuild` `OutputCell` | Bild [WorldView.cs](game/WorldView.cs) `DrawBelt` `ItemPosition` | `tests logic` |
| Splitter, Bandbrücke, Band über Band ziehen | [Junctions.cs](sim/Junctions.cs) `Splitter` `Crossing` `BridgeFor` `AlignCrossings`, Regeln [docs/baender.md](docs/baender.md) | Bild [Junctions.cs](game/Junctions.cs) `DrawSplitter` `DrawDeck`, Ziehen [Main.cs](game/Main.cs) `LayBelt` `LayBridge` `FitDir`, Bauplan [PlanArt.cs](game/PlanArt.cs) | `tests baender 60`, `--playtest=baender` |
| Erze, Vorkommen | [Ores.cs](sim/Ores.cs) `OreUnder` `PlaceOres` | Karte [MapGenerator.cs](sim/MapGen/MapGenerator.cs) `PlaceCoal` | `tests logic`, `tests wind 12` |
| Strom kommt nicht an, Kabelverlust, Engpass, Reihenfolge der Kraftwerke | [Power.cs](sim/Power.cs) `StepPower` `SolveGrid` `Distribute` `LimitOf`, Verbindung `Links` `RebuildGrid`, Verlust `CableLossPpmAt` `Deliver`, Reihenfolge [Sources.cs](sim/Sources.cs) `Rank` | [Hud.Details.cs](game/Hud.Details.cs) `PowerProblem`, Kabelbild [WorldView.Power.cs](game/WorldView.Power.cs) | `tests logic`, `tests netz 500` |
| Strommasten, Strom für Maschinen | [Poles.cs](sim/Poles.cs) `RebuildPoles` `PowerFactory` | [WorldView.Poles.cs](game/WorldView.Poles.cs) | `tests logic` |
| Kohlekraftwerk 1 und 2, Kohlemühle | [Power.cs](sim/Power.cs) `Plant` `PowerRules`, [Mill.cs](sim/Mill.cs) `PlantSpec` `Mill` | Bild [Buildings.cs](game/Buildings.cs) `DrawPlant2` `DrawMill` | `tests logic` |
| Wann etwas frei wird (sichtbar, ausgegraut) | [Mill.cs](sim/Mill.cs) `StateOf` `NeededFor`, [Research.cs](sim/Research.cs) `Knows` `ResearchTree` | [Hud.Bar.cs](game/Hud.Bar.cs) `UpdateCard`, eigene Regeln [Export.cs](sim/Export.cs) `StateOfExport`, [Freight.cs](sim/Freight.cs) `StateOfFreight` | `tests logic`, `tests research` |
| Fabriken, Rezepte, Bauteile | [Works.cs](sim/Works.cs) `WorksSpec` `Recipe` `RateOf` | [Buildings.cs](game/Buildings.cs) `DrawWorks` | `tests wind 12` |
| Windräder, Abstand, Flaute | [Sources.cs](sim/Sources.cs) `Turbine` `YieldAt` `RebuildWind`, Flaute `WindRules` `StepWind` | [Buildings.cs](game/Buildings.cs) `DrawWindPlan` | `tests wind 12`, `tests netzwind 300` |
| Batterien, Sandspeicher, Nacht reicht nicht | [Store.cs](sim/Energies/Store.cs) `ChargeStores`, [Battery.cs](sim/Battery.cs), reicht die Nacht [Night.cs](sim/Energies/Night.cs) `LimitGrowth` `NightHolds` `PlanDays`, [DayPlan.cs](sim/Energies/DayPlan.cs) `Run` | [Power.cs](sim/Power.cs) `SolveGrid` | `tests wind 12`, `tests sonne`, `tests windmix 100` |
| Solarmodule, Spiegel, Salzturm, Schatten | [SunField.cs](sim/Energies/SunField.cs) `YieldOf` `SootyAt` `ShareSun`, [SunTower.cs](sim/Energies/SunTower.cs) `MirrorYieldAt`, Zahlen [SunRules.cs](sim/Energies/SunRules.cs) | [Energies.View.cs](game/Energies.View.cs), Fläche ziehen [Area.cs](sim/Energies/Area.cs) `PlanArea`, [Energies.Main.cs](game/Energies.Main.cs) `FinishArea` | `tests sonne`, `tests netzsonne 300` |
| Öl: Pumpe, Ölkraftwerk, Motorenhalle | [Oil.cs](sim/Energies/Oil.cs) `Pump` `Burner` `StepOil` `PlanOil` | [Energies.Oil.Texts.cs](game/Energies.Oil.Texts.cs) `OilProblem` | `tests oel`, `tests netzoel` |
| Rohre, Tanks, Raffinerie | [Pipes.cs](sim/Energies/Pipes.cs) `RebuildPipes` `PipeJoins` `TryPlanPipe` `DrawPipe`, [Refinery.cs](sim/Energies/Refinery.cs) `Refiner` | Ziehen mit der Maus [Main.cs](game/Main.cs) `DragPipe` `LayPipe`, Bild [Energies.Oil.View.cs](game/Energies.Oil.View.cs) | `tests oel` |
| Stadt wächst nicht, Stadt-Level, Bedarf am Abend | [City.cs](sim/City.cs) `Grow` `CityLimit` `CityRules` `SetTime` `LacksForLevelKw` `TicksToLevel`, Bedarf, Dauer und Stadttypen [CityPlan.cs](sim/Cities/CityPlan.cs) `Stages` `CityTypes` | Was übrig ist [Power.cs](sim/Power.cs) `SolveGrid` `CountReach`, Nacht [Night.cs](sim/Energies/Night.cs) `LimitGrowth`, Balken [LevelBar.cs](game/LevelBar.cs) `Paint`, Texte [Hud.Details.cs](game/Hud.Details.cs) `NextLevel` `UntilLevel` `Growth`, Schild [RegionPlates.cs](game/RegionPlates.cs) | `tests logic`, Tempo ausrechnen `tests region` |
| Aussehen und Grundriss der Städte | [CityShapes.cs](sim/Cities/CityShapes.cs), [CityLayout.cs](sim/Cities/CityLayout.cs) `Build` | [WorldView.City.cs](game/WorldView.City.cs), [CityLook.cs](game/CityLook.cs) | maptool `staedte` |
| Verträge, Bonus, Strafe, Vertrauen | [Contracts.cs](sim/Contracts.cs) `StepContracts` `SetOffers` `TrySign` `FindOffers` | [ContractsWindow.cs](game/ContractsWindow.cs), Meinung [Standing.cs](sim/Realm/Standing.cs) `LoyalPrice` | `tests logic`, Meinung `tests konkurrenz 3` |
| Labor, Forschung, Proben | [Research.cs](sim/Research.cs) `ResearchTree` `StepResearch` `TryResearch` | [ResearchWindow.cs](game/ResearchWindow.cs) | `tests research` |
| Baupläne | [Blueprints.cs](sim/Blueprints.cs) `Capture` `FitOf` `PlaceBlueprint` | [Main.Blueprints.cs](game/Main.Blueprints.cs), [PlanArt.cs](game/PlanArt.cs), [Hud.Blueprints.cs](game/Hud.Blueprints.cs) | `tests logic` |
| Figur, Gehilfen, Bauaufträge | [Crew.cs](sim/Crew.cs) `TryPlan` `StepCrew` `StepHelper` | [WorldView.Crew.cs](game/WorldView.Crew.cs), Aufträge auf der Karte [WorldView.Blueprints.cs](game/WorldView.Blueprints.cs) | `tests logic` |
| Verlauf, Statistik, Kurven, Reiter Geld | [History.cs](sim/History.cs) `Record` `Follow` `MoneyLines` `MoneyChange` | [Overview.cs](game/Overview.cs) `ShowMoney`, [Chart.cs](game/Chart.cs) | `tests logic`, `tests anzeige`, `--playtest=anzeige` |
| Güterbahnhof, Firmenlager | [Freight.cs](sim/Freight.cs) `FreightYard` `StepFreight`, [FreightDepot.cs](sim/FreightDepot.cs) `Depot` `PriceAfterParts` | [Freight.cs](game/Freight.cs) `FreightRows` | `tests bahnhof` |
| Region abschließen, Fernleitung mit Umspannwerk, letzte Prüfung | [Export.cs](sim/Export.cs) `StepFinale` `PlanLine` `DarkSpot`, Lieferung ans Land `MeasureExport`, was in der Region bleibt `HoldForNight` `KeepForCalm` `OilForOthers` | [Hud.Regions.cs](game/Hud.Regions.cs), [WorldView.Line.cs](game/WorldView.Line.cs) | `tests abschluss`, `tests naehte` |
| Reise, ruhende Region, was mitkommt | [Regions.cs](sim/Realm/Regions.cs) `Travel` `Merge` `Later` `DayAlone` | [Main.Travel.cs](game/Main.Travel.cs), [RegionsWindow.cs](game/RegionsWindow.cs) `Fits` | `tests regionen` |
| Was eine ruhende Region höchstens einbringt, volle Speicher nach der Rückkehr | [RegionWorth.cs](sim/Realm/RegionWorth.cs) `DayLimit` `MakesPerMinute`, [Night.cs](sim/Energies/Night.cs) `CatchUp` | neue Stromquelle [Power.cs](sim/Power.cs) `DayKw`, gemeinsame Speicher [Store.cs](sim/Energies/Store.cs) `Pot` | `tests regionen`, `tests bahnhof` |
| Karte aus Seed, Biome, Schwierigkeit | [MapGenerator.cs](sim/MapGen/MapGenerator.cs) `Generate`, [Biome.cs](sim/MapGen/Biome.cs), [MapSettings.cs](sim/MapGen/MapSettings.cs) | [Land.cs](sim/Land.cs) `NewRegion` | maptool `pruefen` |
| Spielstand lädt nicht, alte oder beschädigte Stände | [Save.cs](sim/Save.cs) `ToData` `FromData`, [SaveCheck.cs](sim/SaveCheck.cs) `Check` | Datei, Sicherungen [SaveFile.cs](game/SaveFile.cs) `Open` `Write` `Backup`, Fragen dazu [Main.cs](game/Main.cs) `ShowSaveProblem`, Reise [Regions.cs](sim/Realm/Regions.cs) `Merge`, genauer Grund nur im Protokoll | `tests research`, `tests robust`, `tests ganzes 1 kaputt`, `--playtest=team`, `--playtest=speichern` |

## Land, Kontinent, Planet

Schnittstellen und Zuständigkeiten stehen in [docs/ebenen.md](docs/ebenen.md).

| Aufgabe oder Symptom | Einstieg | Hängt zusammen mit | Test |
| --- | --- | --- | --- |
| Ort bekommt keinen Strom, wächst nicht, Leitungen | [BoardStep.cs](sim/Realm/BoardStep.cs) `Distribute` `SetLimits` `Grow`, Gründe `Plan`, welche Leitungen zählen `LinesTo` `Fed`, Verteilung [FlowNet.cs](sim/Realm/FlowNet.cs) | Konkurrent hält Wachstum an [Rivals.cs](sim/Realm/Rivals.cs) `GrowthPercent`, [BoardPlates.cs](game/BoardPlates.cs), [BoardDetails.Place.cs](game/BoardDetails.Place.cs) `Reason` | `tests ebenen 60` |
| Werke: Bauplatz, Preis, Ertrag, Umbau | [Board.cs](sim/Realm/Board.cs) `Why` `Quote` `MeanPercent` `Upgrade` `Convert`, Werte [StationSpec.cs](sim/Realm/StationSpec.cs), Bezahlen mit Teilen [FreightDepot.cs](sim/FreightDepot.cs) `PriceAfterParts` `Pay` | [BoardHand.cs](game/BoardHand.cs), [BoardBar.cs](game/BoardBar.cs), [BoardDetails.Station.cs](game/BoardDetails.Station.cs) | `tests ebenen 60` |
| Prüfung einer Ebene, Leitungsausfall | [BoardExam.cs](sim/Realm/BoardExam.cs) `StartExam` `StepExam` `NextOutage`, darf man antreten [Rivals.cs](sim/Realm/Rivals.cs) `StartExam` `Judge`, wächst ein Ort noch von allein `Grows`, Ende des Spiels [Realm.cs](sim/Realm/Realm.cs) `EndingDue` | [BoardForecast.cs](game/BoardForecast.cs) `ExamButton`, Schrift [BoardOpening.cs](game/BoardOpening.cs) | `tests ebenen 60`, `tests konkurrenz 3` |
| Vorschau auf den nächsten Tag | [BoardOutlook.cs](sim/Realm/BoardOutlook.cs) `Outlook` `DaySketch`, [PushNet.cs](sim/Realm/PushNet.cs), hätte ein anderes Netz genug [BoardStep.cs](sim/Realm/BoardStep.cs) `OtherNetHelps` | [BoardForecast.cs](game/BoardForecast.cs), [BoardForecastDay.cs](game/BoardForecastDay.cs) | `tests ebenen 60` |
| Geld, Einnahmen, Ebene öffnen, Befehle | [Realm.cs](sim/Realm/Realm.cs) `Step` `Open` `Do` | [BoardMoney.cs](game/BoardMoney.cs), [BoardLayers.cs](game/BoardLayers.cs) | `tests ebenen 60` |
| Größe, Tempo, Ortstypen, Gesetze, Klima je Ebene | [Layers.cs](sim/Realm/Layers.cs) `Layers` `Climates` `PlaceTypes` `Laws` | [BoardDetails.Place.cs](game/BoardDetails.Place.cs) | `tests ebenen 60` |
| Wetter, Gezeiten, Sonnensturm | [Weather.cs](sim/Realm/Weather.cs) | [BoardStep.cs](sim/Realm/BoardStep.cs) `WeatherAt` | `tests ebenen 60` |
| Forschung je Ebene | [RealmResearch.cs](sim/Realm/RealmResearch.cs) `RealmTree` | [ResearchWindow.Realm.cs](game/ResearchWindow.Realm.cs) | `tests ebenenforschung` |
| Konkurrenten, Preise, Kauf, Bündnis | [Rivals.cs](sim/Realm/Rivals.cs) `Compete` `SetPrice` `Buy`, Firmen [RivalTable.cs](sim/Realm/RivalTable.cs) | [RivalsPage.cs](game/RivalsPage.cs) | `tests konkurrenz 3` |
| Ansehen, Gruppen, Kampagne, Skandal | [Standing.cs](sim/Realm/Standing.cs) `Step` `Campaign`, [Factions.cs](sim/Realm/Factions.cs) | [StandingPage.cs](game/StandingPage.cs) | `tests konkurrenz 3`, Strom der ruhenden Regionen und Baupläne `tests naehte` |
| Form von Land und Planet, Orte, Vorkommen | [BoardGenerator.cs](sim/Realm/BoardGenerator.cs) `Generate`, [PlanetShape.cs](sim/Realm/PlanetShape.cs) | [BoardMap.cs](sim/Realm/BoardMap.cs) `FrameIn` | `tests ebenen 60` |
| Kartenbild, Weltkugel, Eis an den Polen, Dinge auf der Karte | [RealmPaint.cs](game/RealmPaint.cs) `Dry`, [RealmGlobePaint.cs](game/RealmGlobePaint.cs) `Land` `Sea`, [RealmThings.cs](game/RealmThings.cs) | Gelände [BoardGenerator.cs](sim/Realm/BoardGenerator.cs) `Shape` (ändert neue Karten), [RealmView.cs](game/RealmView.cs), [IBoardMap.cs](game/IBoardMap.cs) | `--realmtest` |
| Zoomen und Schieben durch die Ebenen | [RealmCamera.cs](game/RealmCamera.cs), [Main.Realm.cs](game/Main.Realm.cs) | [RealmCheck.cs](game/RealmCheck.cs) | `--realmtest`, Kamera ohne Bild: `godot --headless --path . res://game/realm_probe.tscn -- --pruefen=8` |
| Leisten, Tafeln, Eingaben auf der Karte | [BoardUi.cs](game/BoardUi.cs) `Handle` `Send`, [Main.Board.cs](game/Main.Board.cs), Leitung ziehen [BoardHandLine.cs](game/BoardHandLine.cs) | [Hud.Realm.cs](game/Hud.Realm.cs) | `--playtest=land` |

## Bedienung und Bild

| Aufgabe oder Symptom | Einstieg | Hängt zusammen mit | Test |
| --- | --- | --- | --- |
| Text beim Draufzeigen, Detailansicht nach Klick | [Hud.Details.cs](game/Hud.Details.cs) `TipFor` `RowsFor` `Problem` | Öl und Solar [Energies.Oil.Texts.cs](game/Energies.Oil.Texts.cs), [Energies.Texts.cs](game/Energies.Texts.cs) | `--playtest=fabrik` |
| Leiste unten, Katalog, Namen und Beschreibungen | [Hud.Bar.cs](game/Hud.Bar.cs), [Catalog.cs](game/Catalog.cs) | [Main.cs](game/Main.cs) `Tool` `Select` | `--playtest=fabrik` |
| Maus und Tasten, Bauen durch Ziehen | [Main.cs](game/Main.cs) `OnMouseButton` `DragBuild`, Tasten `Do`, Belegung [Settings.cs](game/Settings.cs) `Act` | [SettingsPanel.cs](game/SettingsPanel.cs) | `--playtest=fabrik` |
| Regionsansicht, Herauszoomen aus der Fabrik | [RegionView.cs](game/RegionView.cs) `RegionNetwork`, [Main.Region.cs](game/Main.Region.cs) | [RegionGround.cs](game/RegionGround.cs), [RegionPlates.cs](game/RegionPlates.cs) | `--regiontest` |
| Bilder der Gebäude, Schatten, Animation | [Buildings.cs](game/Buildings.cs), laden [Atlas.cs](game/Atlas.cs) | [WorldView.cs](game/WorldView.cs) `BoxOf` `Pick` | `--shot=`, fehlende Bilddateien `tests ganzes 1 dateien` |
| Boden, Bäume, Brücken, Tag und Nacht | [Ground.cs](game/Ground.cs), [LandStyle.cs](game/LandStyle.cs), [Daylight.cs](game/Daylight.cs) | | `--shot=` |
| Malen im Hintergrund, Absturz beim Schließen | [Background.cs](game/Background.cs) `Run` `End` | [RegionView.cs](game/RegionView.cs), [RealmView.cs](game/RealmView.cs), [RegionsWindow.cs](game/RegionsWindow.cs) | mit `--steps=3000 --sichern=DATEI` oft beenden |
| Texte, Übersetzung, Sprache wählen | [docs/texte.md](docs/texte.md), [Texts.cs](sim/Texts.cs) `T` `TextList` `Languages`, Englisch in `sim/texte/en` | Wahl [Settings.cs](game/Settings.cs) `SetLanguage`, [Main.cs](game/Main.cs) `Retell`, Werkzeug [Program.cs](tools/texte/Program.cs) | `tests texte`, `dotnet run --project tools/texte -- pruefen`, am Bildschirm `--sprachwechsel` und `--sprache=en --texte` |
| Klang: zu laut, zu leise, falscher Moment | Lautstärke, Häufigkeit und Gruppe je Klang in [klaenge.json](game/klang/klaenge.json), Abspielen und Mischpult [Sounds.cs](game/Sounds.cs) `Play` `PlayAt` `ApplyVolume` | wann etwas klingt: Schleifen und Ereignisse [Soundscape.cs](game/Soundscape.cs) `HearMachines` `Scan` `Watch`, passend zum Bild [WorldView.Sound.cs](game/WorldView.Sound.cs) `StepMine` `StepRotor` `PartCount`, Regler [Settings.cs](game/Settings.cs) `SetVolume` | `--playtest=klang`, zum Anhören `--klangfilm` und `--klangreise=` in [DevTools.Sound.cs](game/DevTools.Sound.cs) |
| Einen Klang neu rechnen | [machen.py](tools/klang/spiel/machen.py), ausmessen [messen.py](tools/klang/spiel/messen.py), Aufnahme aus dem Spiel ausmessen [film.py](tools/klang/spiel/film.py) | Quellen [werkstatt](tools/klang/werkstatt/machen.py), [klingend](tools/klang/klingend/machen.py) | `--playtest=klang`, fehlende Dateien `tests ganzes 1 dateien` |
| Einheiten, Zahlenformat | [Units.cs](game/Units.cs) | auf den Karten [BoardText.cs](game/BoardText.cs) | |
| Farben, Rahmen, Schrift der Fenster | [UiTheme.cs](game/UiTheme.cs) | | `--shot=` |
| Fenster liegen aufeinander, etwas ist abgeschnitten, Esc, Mausrad geht durch | [Hud.cs](game/Hud.cs) `Behind` `Covers`, auf der Karte [Hud.Realm.cs](game/Hud.Realm.cs) `HideForMap` | Prüfung [DevTools.Windows.cs](game/DevTools.Windows.cs) `Flaws` `WindowManners` | `--playtest=fenster` |
| Spiel wird mit der Zeit langsamer, Bilder oder Knoten sammeln sich | [DevTools.Endurance.cs](game/DevTools.Endurance.cs) `PlaytestCosts` `PlaytestEndurance` | [Main.Travel.cs](game/Main.Travel.cs) `Enter`, [RealmView.cs](game/RealmView.cs) | `--playtest=ansammeln` |
| Startbildschirm, neue Welt, Einstellungen | [StartScreen.cs](game/StartScreen.cs), [SettingsPanel.cs](game/SettingsPanel.cs) | [Main.cs](game/Main.cs) `NewGame` | `--start`, Fenster und Vollbild `--windowtest`, Einstellungen `--playtest=fabrik` |
| Bilder, Clip und Titelbild für die Seite auf itch.io | Spielstände bauen [Scene.cs](tests/Scene.cs) `Run`, filmen [DevTools.Clip.cs](game/DevTools.Clip.cs) | Skripte [staende.sh](tools/itch/staende.sh), [bilder.sh](tools/itch/bilder.sh), [alle.sh](tools/itch/alle.sh), [schnitt.sh](tools/itch/schnitt.sh), [gif.sh](tools/itch/gif.sh), [titel.py](tools/itch/titel.py) | `--clip=`, `--shot=` |
| Windows-Fassung, Versionsnummer | [windows-bauen.sh](tools/windows-bauen.sh), [windows.yml](.github/workflows/windows.yml) | Spieleranleitung [liesmich.txt](tools/liesmich.txt), englisch [readme.txt](tools/readme.txt), Lizenzen [lizenzen.txt](tools/lizenzen.txt) | |

## Änderungen, die viele Stellen treffen

Neues Gebäude, neue Stromquelle, neues Feld im Spielstand, neue Handlung des Spielers: Schritt für Schritt in [docs/fabrik.md](docs/fabrik.md), Abschnitt „Änderungen, die viele Stellen treffen“.

## Tests

`dotnet run --project tests -c Release -- TEIL`, hier kurz `tests TEIL`. Nur die Teile laufen lassen, die in der Zeile stehen, vor der Übergabe zusätzlich `tests logic`. Am Ende steht „Alle Tests bestanden.“ oder wie viele fehlgeschlagen sind, jeder Fehler beginnt mit `FEHLER`.

| Teil | Prüft | Datei in `tests/` |
| --- | --- | --- |
| `tests logic` | Kern der Fabrik: Strom, Masten, Stadt, Verträge, Baupläne, Mühle, Gehilfen, Verlauf, Wiederholung | `PowerTests` `CityTests` `ContractTests` `BlueprintTests` `ReplayTests` und weitere |
| `tests anzeige`, dahinter Ordner mit weiteren Spielständen | Was nur ein Fenster zeigt: der Reiter Geld geht auf, das Ende kommt genau einmal, Hinweise der Forschung | `DisplayTests` |
| `tests research`, `tests wind 12`, `tests sonne`, `tests oel`, `tests oelland` | Forschung, Wind mit Fabriken und Batterien, Solar, Öl, Öl nach der Reise | `ResearchTests` `WindTests` `SunTests` `OilTests` |
| `tests baender 60` | Splitter und Bandbrücken: teilen, kreuzen, umbauen, ziehen, speichern, zufällige Knäuel | `JunctionTests` |
| `tests netz 500`, `tests netzwind 300`, `tests netzsonne 300`, `tests netzexport 300`, `tests netzoel 200`, `tests windmix 100` | Zufällige Netze, jedes Feld nachgerechnet (Zahl ist die Menge, mehr dauert länger) | `GridTests` `OilTests` `WindMixTests` |
| `tests abschluss`, `tests regionen`, `tests bahnhof`, `tests naehte` | Fernleitung und Prüfung, Reise, Güterbahnhof, was zwischen zwei Bereichen passiert | `ExportTests` `RegionTests` `RegionLeaveTests` `FreightTests` `SeamTests` |
| `tests ebenen 60`, `tests ebenenforschung`, `tests konkurrenz 3` | Land bis Planet, Forschung je Ebene, Konkurrenten und Ansehen | `RealmLogicTests` (ein Abschnitt allein: `tests ebenen 60 Outages`) `RealmPreviewTests` `RealmResearchTests` `MarketTests` `MarketEdges` |
| `tests robust`, `tests zufall 12`, `tests gross`, `tests perf` | Unsinn und beschädigte Stände, wilde Spieler, riesige Fabriken, Tempo | `ThoroughTests`, `perf` in `Program` |
| `tests ganzes 1`, `tests ganzes 1 kaputt`, `tests ganzes 1 dateien` | Ganze Spiele über alle Ebenen, jedes Feld im Spielstand beschädigt, alle Bilddateien da | `WholeGameTests` |
| `tests wildebenen 24`, dahinter erster Seed und Ordner mit Spielständen | Wilde Spieler auf Land, Kontinent und Planet, alle Schwierigkeiten, Stände 0.8 bis 0.11 (24 Spiele dauern etwa 45 s) | `WildRealmTests` |
| `tests abend 60`, `tests bandwerk 60` | Drei Tage mit vielen Städten und Ausfällen, Splitter und Brücken in laufenden Fabriken (je etwa 75 s) | `EveningTests` |
| `tests vergleich STAND ...` | Spielt Stände einen Tag weiter, zum Vergleich zweier Fassungen | `EveningTests.Compare` |
| `tests balance`, `tests region`, `tests einstieg` | Prüft nichts, druckt nur das ausgerechnete Spieltempo für Zahlen und Preise | `Balance` `RegionBalance` `StartTests` |

**Dauer** auf einem freien Rechner mit 4 Kernen, je Teil allein: die meisten unter 40 s, `ganzes 1 spiel` 1 min, `oel` 80 s, `regionen` 4 min, `ganzes 1 kaputt` 5 bis 9 min, `netzoel 200` 6 bis 7 min (`netzoel 80` 2,5 min). `ganzes 1` ohne Zusatz enthält alle seine Abschnitte. Auf einem vollen Rechner dauert alles ein Mehrfaches. Was länger als eine Minute braucht, nur starten, wenn die Zeile es nennt, im Hintergrund laufen lassen und währenddessen weiterarbeiten.

Mehrere Teile gleichzeitig: erst bauen, dann `dotnet run --project tests -c Release --no-build -- TEIL`. Die gebauten Dateien nicht woanders hinkopieren, einige Teile lesen `tests/spielstaende/` relativ dazu. `gross` und `perf` messen Zeiten und laufen nur allein. Auch `logic`, `sonne`, `ebenen` und `ganzes` haben einzelne Zeitgrenzen: Scheitert auf einem vollen Rechner nur so eine, den Teil allein wiederholen.

Am Bildschirm: `dotnet build Fabrik.csproj`, dann `xvfb-run -a godot --path . -- --playtest=fabrik` (weitere: `team` `baender` `klang` `wind` `solar` `oel` `bahnhof` `forschung` `land` `anzeige` `abschluss` `speichern` `dauer`, `weg` geht alle Stationen der Region durch und schreibt mit `,ORDNER` Bilder und alle Texte, `fenster` geht jedes Fenster in sieben Bildgrößen durch, `fenster,,-` prüft nur Esc, Mausrad und Klicks, `ansammeln` misst, ob mit der Zeit etwas liegen bleibt). Welt wählen mit `--karte=3,wiese` (`fabrik` nur ohne, er rechnet mit festen Feldern der kleinen Karte), Stand laden mit `--laden=DATEI`, ein Bild machen mit `--shot=DATEI`. Alles in [DevTools.cs](game/DevTools.cs) und den `DevTools.*.cs` daneben. `--realmtest`, `--regiontest`, `--playtest=abschluss`, `weg` und `fenster` brauchen `--karte=3,wiese`, `land`, `ansammeln`, `speichern` und `dauer` (Stunden im Schnelllauf, misst den Speicher) brauchen einen Stand aus `/mnt/project-files/ebenen/staende/echt/`.
