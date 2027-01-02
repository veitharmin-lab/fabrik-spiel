# Einstieg A bis D, alte und neue Wachstumsregel

Vier Lagen auf derselben Karte, am selben Platz, zur selben Tageszeit (Vormittag, 35 % des Tages). Nach `tests kette vergleich 20` je 20 Minuten weitergespielt, ohne etwas zu bauen. Alt ist der Stand f35d200 vom 1.1.2027, neu der mit der Regel „nur was die Minen auf Dauer liefern“.

| Lage | | Stadt, Strom und Bedarf | teils dunkle Fenster | ganze Stadt kurz aus | Kräne |
| --- | --- | --- | --- | --- | --- |
| A · eine Mine | alt | 3 von 4 MW | die ganze Zeit | 6 Mal | 0 |
| | neu | 3 von 3 MW | 5 % der Zeit, nur abends | nie | 0 |
| B · zwei Minen | alt | 6 von 7 MW | 96 % der Zeit | 5 Mal | 0 |
| | neu | 6 von 6 MW | 4 % der Zeit, nur abends | nie | 0 |
| C · vier Minen | alt | 8 von 8 MW | 19 % der Zeit, nur abends | nie | 0 |
| | neu | 8 von 8 MW | 13 % der Zeit, nur abends | nie | 0 |
| D · gerade ausgebaut | alt | wächst von 8 auf 25 MW in 14 Minuten | nie | nie | 5, am Ende 0 |
| | neu | wächst von 8 auf 26 MW in 15 Minuten | nie | nie | 5, am Ende 0 |

Abends braucht die Kleinstadt 10 % mehr. Ohne Reserve gehen dann ein paar Fenster aus. Das ist so gewollt und gehört nicht zu dieser Regel.

Die vier Vorlagen baut `tests kette vorlagen ORDNER` ([FirstTownScenes.cs](../../tests/FirstTownScenes.cs)).
