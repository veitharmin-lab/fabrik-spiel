# Texte und Sprachen

Das Spiel gibt es auf Deutsch und Englisch. Im Code stehen die deutschen Texte, die englischen in [sim/texte/en](../sim/texte/en). Die Technik dahinter ist [Texts.cs](../sim/Texts.cs).

## Einen Text schreiben

```csharp
label.Text = T("kein Kabel");
label.Text = T($"es fehlen {Units.Power(kw)}");
```

Dann in eine Datei in `sim/texte/en` (Fabrik und Region in `fabrik`, Solar und Öl in `energien`, große Fenster in `fenster`, Land bis Planet in `karten`, Menüs in `menue`, Leisten und Fenster selbst einrichten in `bedienung`, Artikel des Lexikons in `lexikon-*`, feste Tabellen in `tabellen`, Splitter und Bandbrücke in `baender`, Ortsnamen in `ortsnamen`). Neue Dateien dort liest das Spiel von selbst mit. Je Text zwei Zeilen:

```
kein Kabel
= no cable
es fehlen {0}
= {0} short
```

- Werte heißen der Reihe nach `{0}`, `{1}`, samt Zahlenformat wie im Code: `$"{x:0.#} km"` ist `{0:0.#} km`. Die Übersetzung darf sie umstellen oder weglassen.
- `{0:low}` beginnt klein, `{0:cap}` groß, `{0:?town|towns}` ist Einzahl oder Mehrzahl.
- `·` am Rand steht für ein Leerzeichen, `\n` für einen Umbruch, `#` am Zeilenanfang für eine Bemerkung.
- Heißt derselbe deutsche Text auf Englisch einmal so und einmal so, bekommt er eine Bedeutung: `T("Mast", "Fernleitung")`, in der Datei `Mast [Fernleitung]`.
- Feste Tabellen (`static readonly`) entstehen nur einmal, dort steht kein `T`. Übersetzt wird beim Lesen: Eigenschaft mit `get => T(field)`, Liste vom Typ `TextList`, oder `T(name)` an der Stelle, die ihn zeigt.
- `Low(text)` für Wörter mitten im Satz („3 mines“), `Up(text)` für den Anfang einer Zeile. Auf Deutsch ändern beide nichts.
- Übersetzter Text gehört nie in den Spielstand oder in `World.Checksum`, und verglichen wird nie mit angezeigtem Text.

## Prüfen

- `dotnet run --project tools/texte -- pruefen` nennt Texte ohne Übersetzung und Übersetzungen, die niemand mehr braucht. Mit `offen` dazu auch alle Stellen, denen das `T(...)` noch fehlt.
- `dotnet run --project tools/texte -- setzen` legt `T(...)` um jeden Text, für den es eine Übersetzung gibt. Man kann also schreiben wie bisher, übersetzen und setzen lassen.
- `dotnet run --project tests -c Release -- texte`
- Am Bildschirm wechselt `--sprachwechsel` in den Einstellungen auf Englisch und zurück, mit `--startbild --sprachwechsel` auf dem Startbildschirm.
- Bilder auf Englisch: `--sprache=en` zusätzlich zu `--shot=…`. Prüfläufe (`--playtest=…`) laufen ohne `--sprache` auf Deutsch. Im Prüfcode steht immer der deutsche Text, `FindExact` und `FindLabel` übersetzen ihn selbst, `FindButton` nicht.
- `--laden=STAND --sprache=en --texte=ORDNER` öffnet jedes Fenster, schreibt alle Texte auf, macht Bilder und meldet, was abgeschnitten oder nicht übersetzt ist.

## Einen Zweig von vor den Klammern einmischen

`tools/texte/einmischen.sh ZWEIG` nimmt ihn ohne Streit mit den Klammern auf: Es nimmt die Klammern im Sammelstand kurz weg, mischt ein und setzt sie neu.
