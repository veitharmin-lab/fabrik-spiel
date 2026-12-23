# Kartengenerator

Baut aus einem Seed und einem Biom eine Karte, 256 x 256 Felder. Reines C# ohne Godot und ohne Zusatzpakete, noch **nicht** im Spiel eingebaut.

- `sim/MapGen/` ist der Generator, Namensraum `Fabrik.Sim`.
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

## Neues Biom

In `sim/MapGen/Biome.cs` einen Eintrag ergänzen und in `Biomes.All` hinten anhängen. Es besteht nur aus Werten (Fluss, Seen, Gebirge, Wald, Kohle, Grenzen für die Prüfung). Der Generator bleibt unverändert, solange das Biom keine neue Geländeart braucht. Farben fürs Übersichtsbild: `Looks` in `MapImage.cs`. Danach `pruefen` laufen lassen.

## Beim Einbau beachten

- In den Spielstand gehören Seed, `Biome.Id`, Kartengröße und `MapGenerator.Version`. Das zugeteilte Biom eines Seeds ändert sich, sobald Biome dazukommen. Ändert sich der Generator, ergibt ein alter Seed eine andere Karte, deshalb besser auch das Gelände selbst speichern.
- `World` leitet Startplatz, Stadt und Kohle bisher selbst aus der Größe ab (`StartX`, `StartY`, `City`, `AddCoalPatch`). Das kommt künftig aus `MapData`. Die Tests rechnen mit der alten Karte 64 x 40.
- Neu fürs Spiel: Wasser und Fels sperren Laufen und Bauen, Wald sperrt Bauen, Kabel und Bänder dürfen über Brücken. Das steht nur in `MapData.Walkable`, `Buildable`, `Connectable`.
- Grafik fehlt noch für Wasser, Ufer, Fels, dichten Wald, Straße, Brücke und Wüstenboden.
- Erzeugen dauert auf einem Kern meist unter einer Sekunde, im Bergland auch länger. Nicht im Zeichentakt aufrufen.
- Offen gehalten: Aufdecken beim Laufen ist Sache der Anzeige. Weitere Städte: `MapSettings.Cities`.
