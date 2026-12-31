# Fabrik und Region: Regeln und Schnittstellen

Gegenstück zu [ebenen.md](ebenen.md). Wo eine Aufgabe anfängt, steht in der [Projektlandkarte](../PROJECT_MAP.md), hier nur, was man wissen muss, bevor man den Kern ändert.

## Grundregeln
- **Gleiche Befehle, gleiches Spiel.** `sim/` rechnet in festen Schritten (20 je Sekunde, ein Tag 24.000). Strom, Geld und Waren sind ganze Zahlen, Kommazahlen gibt es nur für Orte der Figuren, Abstände, Anzeigewerte und die Formel der Preise, die danach gerundet wird. Keine Uhr, kein Zufall ohne Seed ([Rng.cs](../sim/MapGen/Rng.cs)), Sinus auf den Karten nur über [Trig.cs](../sim/Realm/Trig.cs) `Fixed`. Ob ein mitgeschriebenes Spiel gleich ausgeht, prüft [ReplayTests.cs](../tests/ReplayTests.cs) in `tests logic`.
- **`game/` ändert die Welt nur über** [Commands.cs](../sim/Commands.cs) `World.Do`. Ergebnis 0 heißt: ging nicht. Lesen darf `game/` alles. Ausnahme sind die Prüfwerkzeuge ([DevTools.cs](../game/DevTools.cs)).
- **Nummern in Listen stehen im Spielstand** (`EntityKind`, `ItemType`, `Terrain`): nur hinten anhängen, ohne Lücken, Zahl ausdrücklich hinschreiben. Bei Forschungen steht die `Id` aus [Research.cs](../sim/Research.cs) `ResearchTree` im Stand, sie wird nie geändert. Vergebene Bereiche: [ebenen.md](ebenen.md).
- Leistung in kW, Energie in kW mal Schritt, Geld in ganzen $, Kohle in Stück zu 1 kg. Umrechnung für die Anzeige in [Units.cs](../game/Units.cs), auf den Karten von Land bis Planet in [BoardText.cs](../game/BoardText.cs).

## Ablauf eines Schritts
[World.cs](../sim/World.cs) `Step`: nach einem Umbau erst `Rebuild` (Ziele, Reihenfolge der Bänder, Netze), dann Bänder, Strom, Verträge, Fernleitung, Forschung, Minen, Mühlen, Fabriken, Öl, Güterbahnhof, Figuren. Einmal je Sekunde: ruhende Regionen, die Ebenen darüber, Preise der Angebote, Verlauf. Rohrnetze entstehen sofort beim Bauen ([Pipes.cs](../sim/Energies/Pipes.cs) `RebuildPipes`).
Wer etwas baut oder abreißt, setzt `_dirty`, bei allem außer Band, Mast, Kabel und Rohr auch `_sunDirty` (Schatten, Ruß, Modulflächen). `Add` und `Remove` tun das schon.

## Bauen
- `TryPlace` baut sofort und fragt nicht, wo die Figur steht. Der Spieler geht über [Crew.cs](../sim/Crew.cs) `TryPlan`: in Reichweite von Figur oder Gehilfen wird sofort gebaut, in Sichtweite entsteht ein bezahlter Auftrag, weiter weg geht es nicht. Baupläne ([Blueprints.cs](../sim/Blueprints.cs) `PlaceBlueprint`) und aufgezogene Flächen ([Area.cs](../sim/Energies/Area.cs) `PlanArea`) legen unbezahlte Aufträge direkt an.
- Abreißen erstattet den vollen Preis des zuletzt gekauften Stücks. Windräder, Batterien, Module und Spiegel kosten kein Geld, sondern ein fertiges Stück ([Works.cs](../sim/Works.cs) `NeedsPiece` `TakePiece`).
- Ein Gebäude hat eine Lage ([World.cs](../sim/World.cs) `LayerOf`): Kabel und Rohre liegen in eigenen Lagen, nicht in `At`.

## Strom
- [Power.cs](../sim/Power.cs) `StepPower` läuft jeden Schritt, `SolveGrid` verteilt nur neu, wenn sich etwas geändert hat. Wer Leistung ändert, ohne umzubauen, setzt `_gridDirty`. Reihenfolge: eigene Fabrik, Verträge, Städte der Reihe nach, dann Fernleitung, Speicher und Labore (auf Wunsch kommen Labore vor den Städten). Reicht es abends nicht für alles, bekommt erst jede Stadt so viel wie am Tag, dann den Aufschlag für den Abend (`day` in `SolveGrid`). Städte nehmen nur ganze Stockwerke ab.
- Welche Quelle zuerst liefert, sagt [Sources.cs](../sim/Sources.cs) `Rank`. Jede Quelle meldet `AvailableKw` (jetzt), `CalmKw` (bei Flaute, zählt für neue Verträge), `ReserveKw` (auf Dauer, zählt für das Wachstum) und `DayKw` (nur für den Verdienst ruhender Regionen).
- Kabel verlieren nach 30 freien Feldern einen festen Anteil je Feld (`CableLossPpmAt`), Masten verteilen im Umkreis ohne Verlust ([Poles.cs](../sim/Poles.cs)).
- Warum ein Kohlekraftwerk nicht mehr liefert, steht in [Power.cs](../sim/Power.cs) `PlantLimit`, warum eine Stadt nicht wächst, in [City.cs](../sim/City.cs) `CityLimit`. Die Texte dazu macht [Hud.Details.cs](../game/Hud.Details.cs) `Problem` und `RowsFor`, für Maschinen am Mast `PowerProblem`.

## Stadt
- Gezählt wird in Schritten (ein Feld, ein Stockwerk). Level, Ausbau und Tagesbedarf sind dieselbe Zahl in drei Ansichten ([City.cs](../sim/City.cs) `Level` `KwOf`). Abends und nachts ändert sich nur der Bedarf (`SetTime`).
- Sie wächst nur in Strom hinein, der übrig ist, solange alle Lichter an sind, ihr Sonderwunsch erfüllt ist und der Strom auch bei Flaute und über Nacht reicht ([Night.cs](../sim/Energies/Night.cs) `LimitGrowth`). Mehr Reserve im Netz macht mehr Baustellen gleichzeitig ([City.cs](../sim/City.cs) `Grow`). Ist der Strom verteilt, bleibt sie stehen und hell (`CityLimit.NoSpare`).
- Was übrig ist, rechnet [Power.cs](../sim/Power.cs) `SolveGrid` in Runden: erst bekommt jede Stadt ihren Bedarf (nachts zählt schon der vom Tag), dann jede ihr nächstes Stockwerk, dann jede ihre Reserve. So wächst keine auf Kosten einer anderen (`RoomKw`). Ruht der Bau, weil Kohle fehlt oder Ruß stört (`City.Held`), hält die Stadt kein Stockwerk und keine Reserve frei. Bekannte Grenze: Eine Rechenstadt, der ihre Reserve fehlt, hält ihr nächstes Haus trotzdem frei. Wind und Öl zählen dabei nur mit dem, was sie auf Dauer geben (`CountRoom`), mit Sonne im Netz entscheidet der Tagesplan (`NightRoomKw`), und `RoomKw` hält sie nur noch auf, wenn ein Kabel voll ist.
- Bekannte Grenze: Kohlekraftwerke zählen mit dem, was ihr Bunker gerade hergibt. Ist er voll, kommt aber zu wenig Kohle nach, wächst die Stadt noch ein Stück weiter, als die Minen auf Dauer tragen.
- `ReachKw` sagt, für wie viel Tagesbedarf der Strom reicht. Daraus kommen das blasse Stück im Balken, „15 MW mehr nötig“ und „in 4 min“. Die Schwelle eines Levels ist immer ein Tageswert (`KwAtLevel`), damit sie nicht mit der Uhrzeit wandert.

## Spielstand
- [Save.cs](../sim/Save.cs) `Data` ist der ganze Stand als JSON. Neue Felder sind freiwillig und stehen am Ende, fehlen sie, gilt der alte Zustand. Alte Stände aus `tests/spielstaende/` laden in den Tests mit.
- `SaveGame.Version` ist die Nummer des Formats, 2 seit 0.13, gelesen wird ab 1. **Sie steigt, sobald ein Feld dazukommt, dessen Fehlen Fortschritt kostet.** Sonst übergeht eine alte Version es still und schreibt den Stand ohne es zurück. `tests spielstand` erinnert bei jedem neuen Feld der obersten Ebene daran.
- Jedes Format hat seinen eigenen Dateinamen, `spielstand2.json` und seine Nachbarn (`SaveFile.Name`). Die Nummer allein schützt nicht: 0.11 und 0.12 legen einen abgelehnten Stand beiseite oder setzen eine alte Sicherung an seine Stelle. Der Stand der Version davor wird einmal abgeschrieben ([SaveFile.cs](../game/SaveFile.cs) `TakeOver`), ihre Dateien werden nur gelesen. Prüfen: `--playtest=team`, mit der echten alten Version `tools/alte-version-pruefen.sh ../v011`.
- [SaveCheck.cs](../sim/SaveCheck.cs) `Check` lehnt Beschädigtes ab, darf aber nie etwas ablehnen, was das Spiel selbst schreibt.
- Beim Reisen legt [Regions.cs](../sim/Realm/Regions.cs) `Merge` fest, was der Firma gehört (kommt mit) und was der Region (bleibt). Für jedes neue Feld wird das in [RegionTests.cs](../tests/RegionTests.cs) `Fields` festgehalten.

## Anzeige
- [WorldView.cs](../game/WorldView.cs) zeichnet die Fabrik nach Tiefe geordnet, Gebäude in [Buildings.cs](../game/Buildings.cs). Bilder kommen über [Atlas.cs](../game/Atlas.cs) aus `game/pixel/`, Regeln in [pixelstil.md](../game/pixel/pixelstil.md).
- Beim Draufzeigen wenig Text (`TipFor`), Einzelheiten erst nach dem Klick (`RowsFor`), beides in [Hud.Details.cs](../game/Hud.Details.cs). Ein- und Ausgänge erkennt man am Bild des Gebäudes. Nur beim Platzieren und Draufzeigen kommt ein kleiner Pfeil dazu ([WorldView.cs](../game/WorldView.cs) `DrawExit`, so von Veith gewünscht).

## Änderungen, die viele Stellen treffen

**Neues Gebäude**, in dieser Reihenfolge, das ähnlichste vorhandene Gebäude mit `git grep` als Vorlage nehmen:
1. Regeln: Nummer hinten in [Entities.cs](../sim/Entities.cs) `EntityKind` (nie umnummerieren, keine Lücke lassen) · [World.cs](../sim/World.cs) `SizeOf` `Turns` `PriceOf` `Owned` `Create` `Add` `Remove` `HelpIfStuck`, Ausgänge `HasChute` `Rebuild`, Aufruf in `Step` · Platzregeln `Fits` und [Land.cs](../sim/Land.cs) `GroundFits` · frei ab [Mill.cs](../sim/Mill.cs) `StateOf` `NeededFor`.
2. Verbraucht es Strom: [Poles.cs](../sim/Poles.cs) `NeedKw` `RebuildPoles` `PowerFactory` und [Mill.cs](../sim/Mill.cs) `Wired`, sonst bekommt es keinen.
3. Spielstand: in der Speicherfunktion des Bereichs (Kohle [Save.cs](../sim/Save.cs) `ToData`, Solar [EnergiesSave.cs](../sim/Energies/EnergiesSave.cs), Öl [Refinery.cs](../sim/Energies/Refinery.cs) `SaveOil`, Fernleitung [Export.cs](../sim/Export.cs) `SaveExport`) und [SaveCheck.cs](../sim/SaveCheck.cs) `Check`. Baupläne nur bei eigener Lage oder wenn es nicht hineindarf: [Blueprints.cs](../sim/Blueprints.cs) `Capture`.
4. Anzeige: [Main.cs](../game/Main.cs) `Tool` · [Catalog.cs](../game/Catalog.cs), [Hud.Bar.cs](../game/Hud.Bar.cs) `UpdateCard` · [Hud.cs](../game/Hud.cs) `PreviewTip`, [Hud.Details.cs](../game/Hud.Details.cs) `TipFor` `RowsFor` `Problem` · [Atlas.cs](../game/Atlas.cs), [WorldView.cs](../game/WorldView.cs), [WorldView.Poles.cs](../game/WorldView.Poles.cs) `DrawFeed`, [PlanArt.cs](../game/PlanArt.cs), [RegionView.cs](../game/RegionView.cs) `RegionNetwork`. Bilder brauchen eine `.import` mit `importer="keep"`.
5. Klang: [Soundscape.cs](../game/Soundscape.cs) `HearMachines` (eine vorhandene Schleife genügt oft), Bauteile, die man zieht, in [WorldView.Sound.cs](../game/WorldView.Sound.cs) `PartCount`.
6. In die Listen der Zufallstests aufnehmen: [ReplayTests.cs](../tests/ReplayTests.cs), [ThoroughTests.cs](../tests/ThoroughTests.cs), [WholeGameTests.cs](../tests/WholeGameTests.cs).

**Neue Stromquelle**, dazu: [Sources.cs](../sim/Sources.cs) `AllSources` (ohne das liefert sie nichts), `Rank`, `CalmKw` (zählt für Verträge), `ReserveKw` (zählt für das Wachstum), `DayKw` (nur für ruhende Regionen, gemeinsame Vorräte in [RegionWorth.cs](../sim/Realm/RegionWorth.cs) `DayLimit`) · Änderungen melden in [Power.cs](../sim/Power.cs) `StepPower` `_gridDirty` · [Night.cs](../sim/Energies/Night.cs) `PlanDays` · Ansehen [Factions.cs](../sim/Realm/Factions.cs) `ClassOf`.
**Neues Feld im Spielstand:** freiwillig und hinten in [Save.cs](../sim/Save.cs) `Data` (oder im Datensatz des Bereichs), dann `ToData` `FromData` und [SaveCheck.cs](../sim/SaveCheck.cs) `Check`. Kostet es Fortschritt, wenn es fehlt, auch die Nummer des Formats erhöhen: [Save.cs](../sim/Save.cs) `Version`, danach [SaveFormatTests.cs](../tests/SaveFormatTests.cs) `Known`. Ein neues Feld in `Data` bleibt von selbst in der Region. Gehört es der Firma, reist es über [Regions.cs](../sim/Realm/Regions.cs) `Merge` mit. In beiden Fällen in die Liste in [RegionTests.cs](../tests/RegionTests.cs) `Fields` eintragen, sonst scheitert `tests regionen`. Alte Stände in `tests/spielstaende/` müssen weiter laden.
**Neue Handlung des Spielers:** [Commands.cs](../sim/Commands.cs) `CommandType` `Do`, Nummernbereiche in [ebenen.md](ebenen.md). `game/` ändert die Welt nie direkt.
