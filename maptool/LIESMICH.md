# Kartengenerator

Baut aus einem Seed und einem Biom eine Karte: eine ganze Region mit 8 bis 12 Städten oder, ohne besondere Einstellung, vier Städte auf 384 x 384 Feldern. Reines C# ohne Godot und ohne Zusatzpakete, noch **nicht** im Spiel eingebaut.

- `sim/MapGen/` ist der Generator, Namensraum `Fabrik.Sim`.
- `sim/Cities/` sind Stadttypen und Stadtwerte, getrennt vom Gelände.
- `maptool/` ist nur Werkzeug: Übersichtsbilder und Prüfung. Gehört nicht ins Spiel.

## Benutzen

    var karte = MapGenerator.Generate(seed, Biomes.Desert);  // gewähltes Biom
    var karte = MapGenerator.Generate(seed);                 // Biom vom Seed zugeteilt
    int seed  = MapGenerator.SeedFromText("Kohle");          // Wort oder Zahl

`karte.Cells` ist das Gelände je Feld, dazu `Cities`, `Coal`, `Start`, `Biome`.

    cd maptool
    dotnet run -c Release -- bild bilder 1 2 3 --biom=wueste
    dotnet run -c Release -- pruefen 400 --biom=bergland
    dotnet run -c Release -- selbsttest

## Region

    var einstellung = MapSettings.Region(seed, Difficulty.Normal);
    var karte = MapGenerator.Generate(seed, biom, einstellung);

Der Seed lost 8 bis 12 Städte aus, `Difficulty` verschiebt die Chancen (leicht im Mittel 9,1, mittel 10, schwer 10,9). Die Karte ist 496 bis 608 Felder breit. Stadt 2 und 3 liegen höchstens 105 und 135 Felder von der ersten entfernt, alle weiteren weiter draußen. `new MapSettings()` ergibt weiterhin vier Städte auf 384 x 384. In den Spielstand gehört auch die Schwierigkeit. Wer nur Seed und Biom weitergibt, bekommt sonst eine andere Karte.

Ab Stadt 5 steigt das Ziel je Stadt um 25 Prozent (`CityPlans.GrowthAfterLastStage`), die Arten wechseln sich ab, nie zweimal dieselbe hintereinander.

## Städte

    var plaene = CityPlans.Roll(seed, karte.Cities.Count);   // plaene[i] gehört zu karte.Cities[i]

Der Generator bestimmt nur, wo Städte liegen und wie groß ihr Grundstück ist (`MapSettings.CitySizes`). Was sie wollen, steht in `sim/Cities/CityPlan.cs` und nutzt einen eigenen Zufallsstrom. Andere Stadtwerte ändern deshalb nie eine Karte und umgekehrt. Beide haben eine eigene `Version`.

- **Stufen** (`CityPlans.Stages`): Grenzen für Zielbedarf und Dauer. Stadt 1 ist immer gleich, ab Stadt 5 wächst das Ziel um 60 % je Stadt.
- **Typen** (`CityTypes.Drawn`): neuer Typ = neuer Eintrag aus Werten. Braucht er eine neue Regel, kommt ein Feld in `CityType` dazu und das Verhalten in die Simulation.
- Das Verhalten selbst (Abendspitze, Kohlelieferung, Luft, Reserve) gibt es noch nicht im Spiel.
- Einheiten: kW/MW, $/MWh, 1 Stück Kohle = 1 kg. Entfernungen stehen in Feldern, Meter je Feld legt das Spiel fest.

## Grundrisse

    var staedte = CityLayouts.BuildAll(karte, plaene);       // staedte[i] gehört zu karte.Cities[i]

Ein `CityLayout` liegt auf ganzen Feldern: `Ground` (Straße, Platz, Hof, Garten), `Lots` in Wachstumsreihenfolge mit Bauart und Variante, `Sockets` am Rand mit Richtung, `Decor`. Koordinaten zählen ab `X`, `Y`. Er entsteht nach der Karte und verändert sie nie.

- `Occupies(x, y)` mit Kartenkoordinaten: dort darf der Spieler nicht bauen. Das ersetzt `MapData.InCity`, das Rechteck `CitySite` ist nur noch der Suchort. `Blocks(x, y)`: dort kann man nicht laufen, Straßen und Gärten sind frei.
- Städte ragen über `CitySite` hinaus. Kabel liegen auf dem Nachbarfeld eines Anschlusses, immer drei Anschlüsse nebeneinander, 12 bei den ersten beiden Städten, sonst 18.
- Ein Baufeld hat vier Ausbaustufen. Leistung je Feld und Stufe = Ziel / (`BuiltCells` * 4), große Gebäude zählen nach Fläche.
- `Build` zeichnet mehrere Entwürfe und nimmt den schönsten, bei dem jeder Anschluss ins Kabelnetz führt und alles erreichbar bleibt. Passt keiner, entsteht mit `Plain` eine schlichte Stadt genau auf dem Grundstück. `Build` scheitert also nie.
- Nach `BuildAll` einmal `CityLayouts.TidyRoads(karte, staedte)` aufrufen, bevor die Welt entsteht. Es macht kurze Wegreste an den Städten zu Wiese.
- Vor Anschlüssen im Norden liegt immer ein Feld Boden, damit kein Haus sie verdeckt.
- Neuer Stadttyp: Form in `CityShapes.cs` zeichnen und in `CityLayouts.Shapes` eintragen, oder eine vorhandene mitbenutzen.
- Der Grundriss lässt sich aus Karte und Plan jederzeit neu berechnen. In den Spielstand gehört er trotzdem oder `CityLayouts.Version`.

Prüfen: `dotnet run -c Release -- staedte 100 --biom=bergland`. Einzelne Stadt als JSON: `grundriss <ordner> <seed> <stadt> <typ>`.

## Spielbar durch die Bauweise

`MapGenerator` baut jede Karte in einem Durchgang. Im Spiel prüft und würfelt er nichts neu. Findet der Zufall keinen Platz für Stadt oder Kohle, nimmt eine feste Suche den ersten passenden und schüttet notfalls Wasser zu. Am Ende stehen die Garantien (`FillUpCoal`, `MakeRoom`, `ShortenCables`, `ClosePockets`): genug Kohle bei jeder Stadt, Bauplatz, kein Kabel mit zu großem Umweg, alles zu Fuß erreichbar.

`MapCheck` läuft nur hier im Werkzeug (`pruefen`, `selbsttest`). Eine Ausnahme wirft der Generator nur bei Einstellungen, die gar nicht zusammenpassen, etwa mehr Städte, als auf die Karte gehen. Nach jeder Änderung an Biomen oder Einstellungen deshalb `pruefen` laufen lassen.

## Neues Biom

In `sim/MapGen/Biome.cs` einen Eintrag ergänzen und in `Biomes.All` hinten anhängen. Es besteht nur aus Werten (Fluss, Seen, Gebirge, Wald, Kohle, Grenzen für die Prüfung). Der Generator bleibt unverändert, solange das Biom keine neue Geländeart braucht. Farben fürs Übersichtsbild: `Looks` in `MapImage.cs`. Danach `pruefen` laufen lassen.

## Mehrere Biome auf einer Karte (vorbereitet)

Das Biom steht je Feld: `MapData.BiomeAt(x, y)`, gespeichert als Nummer in `BiomeCells`, die Liste dazu ist `Palette`. `MapData.Biome` ist das Biom der Startstadt. Bisher füllt der Generator alles mit einem Biom.

Fürs Mischen fehlt noch: Generator und `MapCheck` rechnen mit den Werten von `Biome` für die ganze Karte, `MapImage` und die Grafik im Spiel färben die ganze Karte gleich, und der Spielstand muss `Palette` und `BiomeCells` aufnehmen. Fehlen sie in einem alten Stand, gilt überall `Biome`.

## Beim Einbau beachten

- In den Spielstand gehören Seed, `Biome.Id`, Kartengröße und `MapGenerator.Version`. Das zugeteilte Biom eines Seeds ändert sich, sobald Biome dazukommen. Ändert sich der Generator, ergibt ein alter Seed eine andere Karte, deshalb besser auch das Gelände selbst speichern.
- `World` leitet Startplatz, Stadt und Kohle bisher selbst aus der Größe ab (`StartX`, `StartY`, `City`, `AddCoalPatch`). Das kommt künftig aus `MapData`. Die Tests rechnen mit der alten Karte 64 x 40.
- Neu fürs Spiel: Wasser und Fels sperren Laufen und Bauen, Wald sperrt Bauen, Kabel und Bänder dürfen über Brücken. Das steht nur in `MapData.Walkable`, `Buildable`, `Connectable`.
- Grafik fehlt noch für Wasser, Ufer, Fels, dichten Wald, Straße, Brücke und Wüstenboden.
- Erzeugen dauert auf einem Kern für eine Region etwa 1,2 bis 2,7 Sekunden mit Städten (Befehl `tempo`). Nicht im Zeichentakt aufrufen.
- Offen gehalten: Aufdecken beim Laufen ist Sache der Anzeige. Anzahl der Städte: `MapSettings.Cities`.
