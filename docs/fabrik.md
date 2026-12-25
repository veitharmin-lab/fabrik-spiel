# Fabrik und Region: Regeln und Schnittstellen

Gegenstück zu [ebenen.md](ebenen.md). Wo eine Aufgabe anfängt, steht in der [Projektlandkarte](../PROJECT_MAP.md), hier nur, was man wissen muss, bevor man den Kern ändert.

## Grundregeln
- **Gleiche Befehle, gleiches Spiel.** `sim/` rechnet in festen Schritten (20 je Sekunde, ein Tag 24.000). Strom, Geld und Waren sind ganze Zahlen, Kommazahlen gibt es nur für Orte der Figuren, Abstände und Anzeigewerte. Keine Uhr, kein Zufall ohne Seed ([Rng.cs](../sim/MapGen/Rng.cs)), Sinus auf den Karten nur über [Trig.cs](../sim/Realm/Trig.cs) `Fixed`. Ob ein mitgeschriebenes Spiel gleich ausgeht, prüft [ReplayTests.cs](../tests/ReplayTests.cs) in `tests logic`.
- **`game/` ändert die Welt nur über** [Commands.cs](../sim/Commands.cs) `World.Do`. Ergebnis 0 heißt: ging nicht. Lesen darf `game/` alles.
- **Nummern in Listen stehen im Spielstand** (`EntityKind`, `ItemType`, `Terrain`, `Tech`): nur hinten anhängen, Zahl ausdrücklich hinschreiben. Vergebene Bereiche: [ebenen.md](ebenen.md).
- Leistung in kW, Energie in kW mal Schritt, Geld in ganzen $, Kohle in Stück zu 1 kg. Umrechnung für die Anzeige nur in [Units.cs](../game/Units.cs).

## Ablauf eines Schritts
[World.cs](../sim/World.cs) `Step`: nach einem Umbau erst `Rebuild` (Ziele, Reihenfolge der Bänder, Netze), dann Bänder, Strom, Verträge, Fernleitung, Forschung, Minen, Mühlen, Fabriken, Öl, Güterbahnhof, Figuren. Einmal je Sekunde: ruhende Regionen, die Ebenen darüber, Angebote, Verlauf.
Wer etwas baut oder abreißt, setzt `_dirty`, bei allem, was Schatten wirft, auch `_sunDirty`. `Add` und `Remove` tun das schon.

## Bauen
- `TryPlace` baut sofort und prüft nur Geld und Platz. Der Spieler geht immer über [Crew.cs](../sim/Crew.cs) `TryPlan`: in Reichweite wird sofort gebaut, sonst entsteht ein Auftrag für die Gehilfen.
- Abreißen erstattet den vollen Preis des zuletzt gekauften Stücks. Windräder, Batterien, Module und Spiegel kosten kein Geld, sondern ein fertiges Stück ([Works.cs](../sim/Works.cs) `NeedsPiece` `TakePiece`).
- Ein Gebäude hat eine Lage ([World.cs](../sim/World.cs) `LayerOf`): Kabel und Rohre liegen in eigenen Lagen, nicht in `At`.

## Strom
- [Power.cs](../sim/Power.cs) `StepPower` rechnet jeden Schritt, `SolveGrid` verteilt neu: erst die eigene Fabrik, dann Verträge, dann der Rest an die Städte der Reihe nach. Städte nehmen nur ganze Stockwerke ab.
- Welche Quelle zuerst liefert, sagt [Sources.cs](../sim/Sources.cs) `Rank`. Jede Quelle meldet `AvailableKw` (jetzt) und `DayKw` (auf Dauer). Wachstum und neue Verträge richten sich nach dem Dauerwert, nicht nach dem Augenblick.
- Kabel verlieren einen festen Anteil je Feld (`CableLossPpmAt`), Masten verteilen im Umkreis ohne Verlust ([Poles.cs](../sim/Poles.cs)).
- Warum ein Kraftwerk nicht mehr liefert, steht in [Power.cs](../sim/Power.cs) `PlantLimit`, warum eine Stadt nicht wächst, in [City.cs](../sim/City.cs) `CityLimit`. Die Texte dazu macht [Hud.Details.cs](../game/Hud.Details.cs) `Problem` `PowerProblem`.

## Stadt
- Gezählt wird in Schritten (ein Feld, ein Stockwerk). Level, Ausbau und Tagesbedarf sind dieselbe Zahl in drei Ansichten ([City.cs](../sim/City.cs) `Level` `KwOf`). Abends und nachts ändert sich nur der Bedarf (`KwAtTime`).
- Sie wächst nur in Strom hinein, der übrig ist, solange alle Lichter an sind und ihr Sonderwunsch erfüllt ist. Mehr Reserve im Netz macht mehr Baustellen gleichzeitig (`Grow`). Ist der Strom verteilt, bleibt sie stehen und hell (`CityLimit.NoSpare`).
- Was übrig ist, rechnet [Power.cs](../sim/Power.cs) `SolveGrid` in Runden: erst bekommt jede Stadt ihren Bedarf (nachts zählt schon der vom Tag), dann jede ihr nächstes Stockwerk, dann jede ihre Reserve. So wächst keine auf Kosten einer anderen (`RoomKw`). Nur mit Sonne entscheidet stattdessen der Tagesplan (`NightRoomKw`).
- `ReachKw` sagt, für wie viel Tagesbedarf der Strom reicht. Daraus kommen das blasse Stück im Balken, „es fehlen 12 MW“ und „in 4 min“. Die Schwelle eines Levels ist immer ein Tageswert (`KwAtLevel`), damit sie nicht mit der Uhrzeit wandert.

## Spielstand
- [Save.cs](../sim/Save.cs) `Data` ist der ganze Stand als JSON. Neue Felder sind freiwillig und stehen am Ende, fehlen sie, gilt der alte Zustand. Alte Stände aus `tests/spielstaende/` laden in den Tests mit.
- [SaveCheck.cs](../sim/SaveCheck.cs) `Check` lehnt Beschädigtes ab, darf aber nie etwas ablehnen, was das Spiel selbst schreibt.
- Beim Reisen legt [Regions.cs](../sim/Realm/Regions.cs) `Merge` fest, was der Firma gehört (kommt mit) und was der Region (bleibt). Jedes neue Feld gehört dort hinein.

## Anzeige
- [WorldView.cs](../game/WorldView.cs) zeichnet die Fabrik nach Tiefe geordnet, Gebäude in [Buildings.cs](../game/Buildings.cs). Bilder kommen über [Atlas.cs](../game/Atlas.cs) aus `game/pixel/`, Regeln in [pixelstil.md](../game/pixel/pixelstil.md).
- Beim Draufzeigen wenig Text (`TipFor`), Einzelheiten erst nach dem Klick (`RowsFor`), beides in [Hud.Details.cs](../game/Hud.Details.cs). Ein- und Ausgänge erkennt man am Bild des Gebäudes, nicht an Pfeilen.
