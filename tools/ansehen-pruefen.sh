#!/bin/bash
# Klickt sich durch die Reiter Verträge, Ansehen und Konkurrenten, ohne Bild. Aufruf: tools/ansehen-pruefen.sh /pfad/zu/godot
# Die Schritte erklärt game/RivalsProbe.cs. Vorher einmal "dotnet build Fabrik.csproj".
set -u
cd "$(dirname "$0")/.."
godot=${1:-godot}; dir=$(mktemp -d); trap 'rm -rf "$dir"' EXIT
dotnet build tests -c Release -v q -nologo >/dev/null || exit 1
dotnet run --project tests -c Release --no-build -- konkurrenzstand "$dir" >/dev/null || { echo "Spielstände fehlen"; exit 1; }
STAENDE=$dir dotnet run --project tests -c Release --no-build -- konkurrenzspiel 7 kauf Normal x 1 >/dev/null
bad=0
try() { # Name, Spielstand, Schritte
  if out=$(timeout 120 "$godot" --headless --path . res://game/rivals_probe.tscn -- "--stand=$dir/$2.json" "--folge=$dir,$3" 2>&1); then echo "OK     $1"
  else echo "FEHLER $1"; echo "$out" | grep -v "^\s*$" | tail -4; bad=1; fi
}
try "Vor dem ersten Vertrag gibt es nur Verträge" region-angebot "ist Unterschreiben;nicht Ansehen;nicht Konkurrenten;klick Unterschreiben;rechne 3;ist Ansehen"
try "In der Region zählen nur Verträge" region-kohle "klick Kurort;ist Die Grünen wollen hier keinen Vertrag mit dir;klick Ansehen;nicht Militär;nicht Konkurrenten;klick Städte;ist zahlen etwas mehr;nicht 30 %;klick Grüne;ist zahlen bis 30 % mehr;ist meiden dich;maus Viel Strom aus Kohle;ist Punkte;klick Verträge;ist Freie Leistung"
try "Kampagne an und aus" region-kohle "klick Ansehen;klick Grüne;ist kostet nichts;klick Mittel;ist pro Minute;ist Kampagne läuft;ist hebt stark;klick Keine;ist kostet nichts;nicht Kampagne läuft"
try "Erst fragt die Zeitung, dann kommt der Skandal" land-kohle "klick Ansehen;klick Grüne;nicht Zeitung;rechne 10;ist Eine Zeitung stellt Fragen;ist Zeitung fragt nach;rechne 310;ist Nach dem Skandal;ist kostet nichts;klick Konkurrenten;klick Meldungen;ist Skandal: Deine Werbung war zu schön"
try "Deine Preise" kauf-7-land-60 "klick Konkurrenten;ist Deine Preise;klick Teuer#1;klick Günstig#2;klick Aus;ist Stromamt;klick Stromamt;ist Verkauft nie"
try "Kaufen erst beim zweiten Klick" kauf-7-land-60 "geld 100000000;kunden luftikus 40;klick Konkurrenten;klick Luftikus;klick Kaufen für;ist Wirklich kaufen?;klick Haferkamp;klick Luftikus;ist Kaufen für;klick Kaufen für;klick Wirklich kaufen?;ist Diese Firma gehört dir;ist gehört dir;nicht Kaufen für;klick Meldungen;ist gehört jetzt dir"
try "Bündnis schließen und beenden" kauf-7-land-60 "verhaeltnis stromamt 60;klick Konkurrenten;klick Stromamt;klick Bündnis schließen;ist Partner;klick Bündnis beenden;ist Wirklich beenden?;klick Wirklich beenden?;nicht Bündnis beenden"
try "Gekauft und verbündet wird auf der höchsten Ebene, und das steht da" kauf-7-land-60 "pruefung Passed;tu RealmOpen 1;rechne 2;klick Konkurrenten;ist Du und deine Partner;klick Haferkamp;ist Erst ab 40 % auf dieser Ebene;klick Land;klick Haferkamp;ist Erst ab 40 % auf dem Kontinent"
try "In der Prüfung endet kein Bündnis" kauf-7-land-60 "verhaeltnis stromamt 60;klick Konkurrenten;klick Stromamt;klick Bündnis schließen;pruefung Coming;rechne 1;ist Nicht während der Prüfung;nicht Bündnis beenden;pruefung Locked;rechne 1;ist Bündnis beenden"
try "Was man selbst getan hat, ist keine Neuigkeit" kauf-7-land-60 "punkt nein;verhaeltnis stromamt 60;klick Konkurrenten;klick Stromamt;klick Bündnis schließen;klick Ansehen;rechne 1;punkt nein;klick Konkurrenten;klick Bündnis beenden;klick Wirklich beenden?;klick Ansehen;rechne 2;punkt nein"
try "Neues bleibt neu, auch wenn das Fenster nach einer Reise neu entsteht" land-kohle "punkt nein;klick Ansehen;zu;rechne 330;fenster;punkt ja;auf;klick Ansehen;klick Konkurrenten;klick Meldungen;zu;fenster;punkt nein"
try "Ohne genug Strom kommen keine neuen Kunden, und das steht da" kauf-7-land-30 "knapp luftikus NoPower;klick Konkurrenten;klick Luftikus;ist Noch vorn. Neue Kunden kommen erst, wenn dein Strom reicht;knapp luftikus Evening;klick Du;klick Luftikus;ist erst mit mehr Strom am Abend;knapp luftikus FullLine;klick Du;klick Luftikus;ist deine Leitung zu voll"
try "Ein angekündigter Besuch wartet die Prüfung ab" kauf-7-land-60 "plant stromamt 90;klick Konkurrenten;klick Stromamt;ist Will in 2 min hierher;pruefung Coming;rechne 100;ist Wartet deine Prüfung ab;nicht Kommt gleich hierher"
# Der Knopf der Prüfung steht auf der Karte: War sie schon bereit und jetzt wächst wieder ein Ort, liest man dort den Grund, und der Knopf ist aus
out=$(timeout 120 "$godot" --headless --path . res://game/board_probe.tscn -- "--stand=$dir/kauf-7-land-60.json" "--folge=$dir,ebene 0;kunden;pruefung Ready;rechne 2;warte 2.5;sag;klickknopf Prüfung starten" 2>&1)
if grep -q "wachsen noch\|wächst noch\|noch nicht fertig" <<<"$out" && grep -q "Knopf „Prüfung starten“ ist aus" <<<"$out"; then echo "OK     Solange Orte wachsen, nennt die Prüfung den Grund"; else echo "FEHLER Solange Orte wachsen, nennt die Prüfung den Grund"; echo "$out" | tail -4; bad=1; fi
exit $bad
