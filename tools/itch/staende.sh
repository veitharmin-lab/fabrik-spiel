#!/bin/bash
# staende.sh: baut alle Spielstände für Bilder und Clip nach /tmp/s/saves und setzt die Figur an den richtigen Ort.
# Vorher: dotnet build tests -c Release (im Projektordner starten). Danach bilder.sh und alle.sh.
mkdir -p /tmp/s/saves; S=/tmp/s/saves; H=$(dirname "$0")
for k in "6 wiese" "2 wiese" "4 wiese" "8 wueste"; do set -- $k; dotnet run --no-build --project tests -c Release -- szene $S $1 $1 $2 & done; wait
at() { python3 $H/at.py $S/$1.json /tmp/s/$2.json $3 $4; }
at wiese-6-d-abend 1 306 316; at wueste-8-c-mitte 2 326 287; at wiese-2-d-abend 3 285 262; at wiese-6-e-nacht 6 306 316; at wiese-6-f-wachsen f6 314 311; at wiese-6-c-mitte m6 303 304
