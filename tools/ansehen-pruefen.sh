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
try "In der Region zählen nur Verträge" region-kohle "klick Kurort;ist Die Grünen wollen hier keinen Vertrag mit dir;klick Ansehen;nicht Militär;nicht Konkurrenten;ist zahlen bis 30 % mehr;klick Grüne;ist meiden dich;maus Viel Strom aus Kohle;ist Punkte;klick Verträge;ist Freie Leistung"
try "Kampagne an und aus" region-kohle "klick Ansehen;klick Grüne;ist kostet nichts;klick Mittel;ist pro Minute;ist Kampagne läuft;ist hebt stark;klick Keine;ist kostet nichts;nicht Kampagne läuft"
try "Erst fragt die Zeitung, dann kommt der Skandal" land-kohle "klick Ansehen;klick Grüne;nicht Zeitung;rechne 10;ist Eine Zeitung stellt Fragen;ist Zeitung fragt nach;rechne 310;ist Nach dem Skandal;ist kostet nichts;klick Konkurrenten;klick Meldungen;ist Skandal: Deine Werbung war zu schön"
try "Deine Preise" kauf-7-land-60 "klick Konkurrenten;ist Deine Preise;klick Teuer#1;klick Günstig#2;klick Aus;ist Stromamt;klick Stromamt;ist Verkauft nie"
try "Kaufen erst beim zweiten Klick" kauf-7-land-60 "geld 100000000;kunden luftikus 40;klick Konkurrenten;klick Luftikus;klick Kaufen für;ist Wirklich kaufen?;klick Haferkamp;klick Luftikus;ist Kaufen für;klick Kaufen für;klick Wirklich kaufen?;ist Diese Firma gehört dir;ist gehört dir;nicht Kaufen für;klick Meldungen;ist gehört jetzt dir"
try "Bündnis schließen und beenden" kauf-7-land-60 "verhaeltnis stromamt 60;klick Konkurrenten;klick Stromamt;klick Bündnis schließen;ist Partner;klick Bündnis beenden;ist Wirklich beenden?;klick Wirklich beenden?;nicht Bündnis beenden"
exit $bad
