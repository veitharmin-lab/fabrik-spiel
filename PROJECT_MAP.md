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
| Bauen geht nicht, falscher Platz, Abreißen, Erstattung | [World.cs](sim/World.cs) `CanPlace` `Fits` `TryPlace` `Remove` | Rohre [Pipes.cs](sim/Energies/Pipes.cs) `Clash`, Hinweis am Mauszeiger [Hud.cs](game/Hud.cs) `PreviewTip` | `tests logic` |
| Preis, Teuerung, Upgrades | [World.cs](sim/World.cs) `PriceOf` `CostOf` `TryBuy` | [Hud.Upgrades.cs](game/Hud.Upgrades.cs) | `tests logic`, `tests balance` |
| Förderband, Mine, Ausgänge | [Entities.cs](sim/Entities.cs) `Belt` `Miner` `Advance`, Reihenfolge [World.cs](sim/World.cs) `Rebuild` `OutputCell` | Bild [WorldView.cs](game/WorldView.cs) `DrawBelt` `ItemPosition` | `tests logic` |
| Erze, Vorkommen | [Ores.cs](sim/Ores.cs) `OreUnder` `PlaceOres` | Karte [MapGenerator.cs](sim/MapGen/MapGenerator.cs) `PlaceCoal` | `tests logic`, `tests wind 12` |
| Strom kommt nicht an, Kabelverlust, Engpass, Reihenfolge der Kraftwerke | [Power.cs](sim/Power.cs) `StepPower` `SolveGrid` `Distribute` `LimitOf` | [Hud.Details.cs](game/Hud.Details.cs) `PowerProblem`, Kabelbild [WorldView.Power.cs](game/WorldView.Power.cs) | `tests logic`, `tests netz 500` |
| Strommasten, Strom für Maschinen | [Poles.cs](sim/Poles.cs) `RebuildPoles` `PowerFactory` | [WorldView.Poles.cs](game/WorldView.Poles.cs) | `tests logic` |
| Kohlekraftwerk 1 und 2, Kohlemühle | [Power.cs](sim/Power.cs) `Plant` `PowerRules`, [Mill.cs](sim/Mill.cs) `PlantSpec` `Mill` | Bild [Buildings.cs](game/Buildings.cs) `DrawPlant2` `DrawMill` | `tests logic` |
| Wann etwas frei wird (sichtbar, ausgegraut) | [Mill.cs](sim/Mill.cs) `StateOf` `NeededFor` `Knows` | [Hud.Bar.cs](game/Hud.Bar.cs) `BuildCatalog`, [Research.cs](sim/Research.cs) `ResearchTree` | `tests logic`, `tests research` |
| Fabriken, Rezepte, Bauteile | [Works.cs](sim/Works.cs) `WorksSpec` `Recipe` `RateOf` | [Buildings.cs](game/Buildings.cs) `DrawWorks` | `tests wind 12` |
| Windräder, Abstand, Flaute | [Sources.cs](sim/Sources.cs) `Turbine` `YieldAt` `RebuildWind` | [Buildings.cs](game/Buildings.cs) `DrawWindPlan` | `tests wind 12`, `tests netzwind 300` |
| Batterien, Sandspeicher, Nacht reicht nicht | [Store.cs](sim/Energies/Store.cs) `ChargeStores`, [Battery.cs](sim/Battery.cs), Vorausplanung [Night.cs](sim/Energies/Night.cs) `PlanDays`, [DayPlan.cs](sim/Energies/DayPlan.cs) `Run` | [Power.cs](sim/Power.cs) `SolveGrid` | `tests sonne`, `tests windmix 100` |
| Solarmodule, Spiegel, Salzturm, Schatten | [SunField.cs](sim/Energies/SunField.cs) `YieldOf` `ShareSun`, [SunTower.cs](sim/Energies/SunTower.cs) `MirrorYieldAt` | [Energies.View.cs](game/Energies.View.cs), Fläche ziehen [Area.cs](sim/Energies/Area.cs) `PlanArea` | `tests sonne`, `tests netzsonne 300` |
| Öl: Pumpe, Ölkraftwerk, Motorenhalle | [Oil.cs](sim/Energies/Oil.cs) `Pump` `Burner` `StepOil` `PlanOil` | [Energies.Oil.Texts.cs](game/Energies.Oil.Texts.cs) `OilProblem` | `tests oel`, `tests netzoel` |
| Rohre, Tanks, Raffinerie | [Pipes.cs](sim/Energies/Pipes.cs) `RebuildPipes` `PipeJoins` `TryPlanPipe`, [Refinery.cs](sim/Energies/Refinery.cs) `Refiner` | Ziehen mit der Maus [Main.cs](game/Main.cs) `DragPipe`, Bild [Energies.Oil.View.cs](game/Energies.Oil.View.cs) | `tests oel` |
| Stadt wächst nicht, Stadt-Level, Bedarf am Abend | [City.cs](sim/City.cs) `Grow` `KwAtTime` `CityRules` `CityLimit` | Anzeige [Hud.Details.cs](game/Hud.Details.cs) `Growth` `LevelOf`, Schild [RegionPlates.cs](game/RegionPlates.cs) | `tests logic`, `tests region` |
| Aussehen und Grundriss der Städte | [CityShapes.cs](sim/Cities/CityShapes.cs), [CityLayout.cs](sim/Cities/CityLayout.cs) `Build` | [WorldView.City.cs](game/WorldView.City.cs), [CityLook.cs](game/CityLook.cs) | maptool `staedte` |
| Verträge, Bonus, Strafe, Vertrauen | [Contracts.cs](sim/Contracts.cs) `StepContracts` `TrySign` `FindOffers` | [ContractsWindow.cs](game/ContractsWindow.cs), Meinung [Standing.cs](sim/Realm/Standing.cs) `LoyalPrice` | `tests logic` |
| Labor, Forschung, Proben | [Research.cs](sim/Research.cs) `ResearchTree` `StepResearch` `TryResearch` | [ResearchWindow.cs](game/ResearchWindow.cs) | `tests research` |
| Baupläne | [Blueprints.cs](sim/Blueprints.cs) `Capture` `FitOf` `PlaceBlueprint` | [Main.Blueprints.cs](game/Main.Blueprints.cs), [PlanArt.cs](game/PlanArt.cs), [Hud.Blueprints.cs](game/Hud.Blueprints.cs) | `tests logic` |
| Figur, Gehilfen, Bauaufträge | [Crew.cs](sim/Crew.cs) `TryPlan` `StepCrew` `StepHelper` | [WorldView.Crew.cs](game/WorldView.Crew.cs) | `tests logic` |
| Verlauf, Statistik, Kurven | [History.cs](sim/History.cs) `Record` `Follow` | [Overview.cs](game/Overview.cs), [Chart.cs](game/Chart.cs) | `tests logic` |
| Güterbahnhof, Firmenlager | [Freight.cs](sim/Freight.cs) `FreightYard` `StepFreight`, [FreightDepot.cs](sim/FreightDepot.cs) `Depot` `PriceAfterParts` | [Freight.cs](game/Freight.cs) `FreightRows` | `tests bahnhof` |
| Region abschließen, Fernleitung, letzte Prüfung | [Export.cs](sim/Export.cs) `StepFinale` `PlanLine` `DarkSpot` | [Hud.Regions.cs](game/Hud.Regions.cs), [WorldView.Line.cs](game/WorldView.Line.cs) | `tests abschluss` |
| Reise, ruhende Region, was mitkommt | [Regions.cs](sim/Realm/Regions.cs) `Travel` `Merge` `Later` | [Main.Travel.cs](game/Main.Travel.cs), [RegionsWindow.cs](game/RegionsWindow.cs) | `tests regionen` |
| Karte aus Seed, Biome, Schwierigkeit | [MapGenerator.cs](sim/MapGen/MapGenerator.cs) `Generate`, [Biome.cs](sim/MapGen/Biome.cs), [MapSettings.cs](sim/MapGen/MapSettings.cs) | [Land.cs](sim/Land.cs) `NewRegion` | maptool `pruefen` |
| Spielstand lädt nicht, alte oder beschädigte Stände | [Save.cs](sim/Save.cs) `ToData` `FromData`, [SaveCheck.cs](sim/SaveCheck.cs) `Check` | Datei [SaveFile.cs](game/SaveFile.cs), Reise [Regions.cs](sim/Realm/Regions.cs) `Merge` | `tests logic`, `tests robust`, `tests ganzes 1 kaputt` |

## Land, Kontinent, Planet

Schnittstellen und Zuständigkeiten stehen in [docs/ebenen.md](docs/ebenen.md).

| Aufgabe oder Symptom | Einstieg | Hängt zusammen mit | Test |
| --- | --- | --- | --- |
| Ort bekommt keinen Strom, wächst nicht, Leitungen | [BoardStep.cs](sim/Realm/BoardStep.cs) `Distribute` `SetLimits` `LinesTo` `Grow`, Gründe [Board.cs](sim/Realm/Board.cs) `PlaceLimit` | [BoardPlates.cs](game/BoardPlates.cs), [BoardDetails.Place.cs](game/BoardDetails.Place.cs) `Reason` | `tests ebenen 60` |
| Werke: Bauplatz, Preis, Ertrag, Umbau | [Board.cs](sim/Realm/Board.cs) `Why` `Quote` `MeanPercent` `Upgrade` `Convert`, Werte [StationSpec.cs](sim/Realm/StationSpec.cs) | [BoardHand.cs](game/BoardHand.cs), [BoardBar.cs](game/BoardBar.cs), [BoardDetails.Station.cs](game/BoardDetails.Station.cs) | `tests ebenen 60` |
| Prüfung einer Ebene, Leitungsausfall | [BoardExam.cs](sim/Realm/BoardExam.cs) `StartExam` `StepExam` `NextOutage` | [BoardForecast.cs](game/BoardForecast.cs) `ExamButton` | `tests ebenen 60` |
| Vorschau auf den nächsten Tag | [BoardOutlook.cs](sim/Realm/BoardOutlook.cs) `Outlook` | [BoardForecast.cs](game/BoardForecast.cs), [BoardForecastDay.cs](game/BoardForecastDay.cs) | `tests ebenen 60` |
| Geld, Einnahmen, Ebene öffnen, Befehle | [Realm.cs](sim/Realm/Realm.cs) `Step` `Open` `Do` | [BoardMoney.cs](game/BoardMoney.cs), [BoardLayers.cs](game/BoardLayers.cs) | `tests ebenen 60` |
| Wetter, Gezeiten, Sonnensturm | [Weather.cs](sim/Realm/Weather.cs) | [BoardStep.cs](sim/Realm/BoardStep.cs) `WeatherAt` | `tests ebenen 60` |
| Forschung je Ebene | [RealmResearch.cs](sim/Realm/RealmResearch.cs) `RealmTree` | [ResearchWindow.Realm.cs](game/ResearchWindow.Realm.cs) | `tests ebenenforschung` |
| Konkurrenten, Preise, Kauf, Bündnis | [Rivals.cs](sim/Realm/Rivals.cs) `Compete` `SetPrice` `Buy`, Firmen [RivalTable.cs](sim/Realm/RivalTable.cs) | [RivalsPage.cs](game/RivalsPage.cs) | `tests konkurrenz 3` |
| Ansehen, Gruppen, Kampagne, Skandal | [Standing.cs](sim/Realm/Standing.cs) `Step` `Campaign`, [Factions.cs](sim/Realm/Factions.cs) | [StandingPage.cs](game/StandingPage.cs) | `tests konkurrenz 3` |
| Form von Land und Planet, Orte, Vorkommen | [BoardGenerator.cs](sim/Realm/BoardGenerator.cs) `Generate`, [PlanetShape.cs](sim/Realm/PlanetShape.cs) | [BoardMap.cs](sim/Realm/BoardMap.cs) `FrameIn` | `tests ebenen 60` |
| Kartenbild, Weltkugel, Dinge auf der Karte | [RealmPaint.cs](game/RealmPaint.cs), [RealmGlobePaint.cs](game/RealmGlobePaint.cs), [RealmThings.cs](game/RealmThings.cs) | [RealmView.cs](game/RealmView.cs), [IBoardMap.cs](game/IBoardMap.cs) | `--realmtest` |
| Zoomen und Schieben durch die Ebenen | [RealmCamera.cs](game/RealmCamera.cs), [Main.Realm.cs](game/Main.Realm.cs) | [RealmCheck.cs](game/RealmCheck.cs) | `--realmtest` |
| Leisten, Tafeln, Eingaben auf der Karte | [BoardUi.cs](game/BoardUi.cs) `Handle` `Send`, [Main.Board.cs](game/Main.Board.cs) | [Hud.Realm.cs](game/Hud.Realm.cs) | `--playtest=land` |

## Bedienung und Bild

| Aufgabe oder Symptom | Einstieg | Hängt zusammen mit | Test |
| --- | --- | --- | --- |
| Text beim Draufzeigen, Detailansicht nach Klick | [Hud.Details.cs](game/Hud.Details.cs) `TipFor` `RowsFor` `Problem` | Öl und Solar [Energies.Oil.Texts.cs](game/Energies.Oil.Texts.cs), [Energies.Texts.cs](game/Energies.Texts.cs) | `--playtest=fabrik` |
| Leiste unten, Katalog, Namen und Beschreibungen | [Hud.Bar.cs](game/Hud.Bar.cs), [Catalog.cs](game/Catalog.cs) | [Main.cs](game/Main.cs) `Tool` `Select` | `--playtest=fabrik` |
| Maus und Tasten, Bauen durch Ziehen | [Main.cs](game/Main.cs) `OnMouseButton` `Use` `DragBuild`, Belegung [Settings.cs](game/Settings.cs) `Act` | [SettingsPanel.cs](game/SettingsPanel.cs) | `--playtest=fabrik` |
| Regionsansicht, Herauszoomen aus der Fabrik | [RegionView.cs](game/RegionView.cs) `RegionNetwork`, [Main.Region.cs](game/Main.Region.cs) | [RegionGround.cs](game/RegionGround.cs), [RegionPlates.cs](game/RegionPlates.cs) | `--regiontest` |
| Bilder der Gebäude, Schatten, Animation | [Buildings.cs](game/Buildings.cs), laden [Atlas.cs](game/Atlas.cs) | [WorldView.cs](game/WorldView.cs) `BoxOf` `Pick` | `--shot=` |
| Boden, Bäume, Brücken, Tag und Nacht | [Ground.cs](game/Ground.cs), [LandStyle.cs](game/LandStyle.cs), [Daylight.cs](game/Daylight.cs) | | `--shot=` |
| Einheiten, Zahlenformat | [Units.cs](game/Units.cs) | auf den Karten [BoardText.cs](game/BoardText.cs) | |
| Farben, Rahmen, Schrift der Fenster | [UiTheme.cs](game/UiTheme.cs) | | `--windowtest` |
| Fenster liegen aufeinander, etwas ist abgeschnitten, Esc, Mausrad geht durch | [Hud.cs](game/Hud.cs) `Behind` `Covers`, auf der Karte [Hud.Realm.cs](game/Hud.Realm.cs) `HideForMap` | Prüfung [DevTools.Windows.cs](game/DevTools.Windows.cs) `Flaws` `WindowManners` | `--playtest=fenster` |
| Spiel wird mit der Zeit langsamer, Bilder oder Knoten sammeln sich | [DevTools.Endurance.cs](game/DevTools.Endurance.cs) `PlaytestCosts` `PlaytestEndurance` | [Main.Travel.cs](game/Main.Travel.cs) `Enter`, [RealmView.cs](game/RealmView.cs) | `--playtest=ansammeln` |
| Startbildschirm, neue Welt, Einstellungen | [StartScreen.cs](game/StartScreen.cs), [SettingsPanel.cs](game/SettingsPanel.cs) | [Main.cs](game/Main.cs) `NewGame` | `--start` |
| Windows-Fassung, Versionsnummer | [windows-bauen.sh](tools/windows-bauen.sh), [windows.yml](.github/workflows/windows.yml) | Spieleranleitung [liesmich.txt](tools/liesmich.txt) | |

## Änderungen, die viele Stellen treffen

**Neues Gebäude**, in dieser Reihenfolge: Nummer hinten in [Entities.cs](sim/Entities.cs) `EntityKind` (nie umnummerieren) · [World.cs](sim/World.cs) `SizeOf` `PriceOf` `Owned` `CanPlace` `Create` `Add` `Remove` · [Mill.cs](sim/Mill.cs) `StateOf` `NeededFor` · [Save.cs](sim/Save.cs) `ToData` `FromData` und [SaveCheck.cs](sim/SaveCheck.cs) `Check` · [Blueprints.cs](sim/Blueprints.cs) `Capture` · [Main.cs](game/Main.cs) `Tool` · [Catalog.cs](game/Catalog.cs) · [Hud.Details.cs](game/Hud.Details.cs) `TipFor` `RowsFor` · [Atlas.cs](game/Atlas.cs), [WorldView.cs](game/WorldView.cs), [PlanArt.cs](game/PlanArt.cs), [RegionView.cs](game/RegionView.cs) `RegionNetwork`. Bilder brauchen eine `.import` mit `importer="keep"`.
**Neue Stromquelle:** dazu [Sources.cs](sim/Sources.cs) `DayKw`, gemeinsame Vorräte in [RegionWorth.cs](sim/Realm/RegionWorth.cs) `DayLimit`.
**Neues Feld im Spielstand:** freiwillig und hinten in [Save.cs](sim/Save.cs) `Data`, dann `ToData` `FromData`, [SaveCheck.cs](sim/SaveCheck.cs) `Check` und [Regions.cs](sim/Realm/Regions.cs) `Merge`. Alte Stände in `tests/spielstaende/` müssen weiter laden.
**Neue Handlung des Spielers:** [Commands.cs](sim/Commands.cs) `CommandType` `Do`, Nummernbereiche in [docs/ebenen.md](docs/ebenen.md). `game/` ändert die Welt nie direkt.

## Tests

`dotnet run --project tests -c Release -- TEIL`, hier kurz `tests TEIL`. Nur die Teile laufen lassen, die in der Zeile stehen, vor der Übergabe zusätzlich `tests logic`. Letzte Zeile heißt „Alle Tests bestanden.“, sonst steht `FEHLER` davor.

| Teil | Prüft | Datei in `tests/` |
| --- | --- | --- |
| `tests logic` | Kern der Fabrik: Strom, Masten, Stadt, Verträge, Baupläne, Mühle, Gehilfen, Verlauf, Wiederholung | `PowerTests` `CityTests` `ContractTests` `BlueprintTests` `ReplayTests` und weitere |
| `tests research`, `tests wind 12`, `tests sonne`, `tests oel`, `tests oelland` | Forschung, Wind mit Fabriken und Batterien, Solar, Öl, Öl nach der Reise | `ResearchTests` `WindTests` `SunTests` `OilTests` |
| `tests netz 500`, `tests netzwind 300`, `tests netzsonne 300`, `tests netzexport 300`, `tests netzoel 200`, `tests windmix 100` | Zufällige Netze, jedes Feld nachgerechnet (Zahl ist die Menge, mehr dauert länger) | `GridTests` `OilTests` `WindMixTests` |
| `tests abschluss`, `tests regionen`, `tests bahnhof` | Fernleitung und Prüfung, Reise, Güterbahnhof | `ExportTests` `RegionTests` `FreightTests` |
| `tests ebenen 60`, `tests ebenenforschung`, `tests konkurrenz 3` | Land bis Planet, Forschung je Ebene, Konkurrenten und Ansehen | `RealmLogicTests` `RealmResearchTests` `MarketTests` `MarketEdges` |
| `tests robust`, `tests zufall 12`, `tests gross`, `tests perf` | Unsinn und beschädigte Stände, wilde Spieler, riesige Fabriken, Tempo (`gross` und `perf` nur allein laufen lassen) | `ThoroughTests` |
| `tests ganzes 1`, `tests ganzes 1 kaputt` | Ganze Spiele über alle Ebenen, jedes Feld im Spielstand beschädigt | `WholeGameTests` |
| `tests balance`, `tests region`, `tests einstieg` | Rechnet Spieltempo aus, für Zahlen und Preise | `Balance` `RegionBalance` `StartTests` |

Dieselbe Prüfung mehrmals gleichzeitig: erst bauen, dann `dotnet run --project tests -c Release --no-build -- TEIL`. Die gebauten Dateien nicht woanders hinkopieren, einige Teile lesen `tests/spielstaende/` relativ dazu.

Am Bildschirm: `dotnet build Fabrik.csproj`, dann `xvfb-run -a godot --path . -- --playtest=fabrik` (weitere: `team` `wind` `solar` `oel` `bahnhof` `forschung` `land` `abschluss` `fenster` `ansammeln`). Welt wählen mit `--karte=3,wiese`, Stand laden mit `--laden=DATEI`, ein Bild machen mit `--shot=DATEI`. Alles in [DevTools.cs](game/DevTools.cs). `land` und `ansammeln` brauchen einen Stand aus `/mnt/project-files/ebenen/staende/echt/`. `fenster` geht jedes Fenster in sieben Bildgrößen durch, `fenster,,-` prüft nur Esc, Mausrad und Klicks.
