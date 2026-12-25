#!/bin/bash
# bilder.sh ZIELORDNER [weitere Startargumente, z. B. --sprache=en]: nimmt die Bilder für die Seite auf, 1920x1080.
# 1 bis 5 kommen auf die Seite, der Rest ist Reserve. Vorher staende.sh laufen lassen.
Z=$1; shift; S=/tmp/s/saves; M=--mouse=1106x817; D=$(cd "$(dirname "$0")" && pwd)
E=/mnt/project-files/ebenen/staende/echt # Spielstände mit Land, Kontinent und Planet
karte() { (cd "$D/../.." && timeout 200 xvfb-run -a -s "-screen 0 1920x1080x24" godot --path . --resolution 1920x1080 -- --laden=$E/$2.json --clip=karte:$3,/tmp/s/$1.png "${@:4}" > /tmp/s/$1.log 2>&1); }
$D/shot.sh 1 --laden=/tmp/s/1.json --zoom=0.75 $M "$@" &
$D/shot.sh 2 --laden=/tmp/s/2.json --zoom=0.66 $M "$@" &
$D/shot.sh 3 --laden=$S/wiese-4-c-mitte.json --zoom=0.055 $M "$@" &
wait
karte 4 wueste-2-land-mitte 0 "$@" &
karte 5 berge-5-planet-mitte 2 "$@" &
karte 6 wiese-1-planet-mitte 1 "$@" &
wait
$D/shot.sh 7 --laden=/tmp/s/2.json --contracts "$@" &
$D/shot.sh 8 --laden=/tmp/s/6.json --zoom=0.75 $M "$@" &
$D/shot.sh 9 --laden=/tmp/s/3.json --zoom=0.62 $M "$@" &
wait
for p in 1:fabrik-und-stadt-am-abend 2:windraeder-bauen-in-der-wueste 3:die-ganze-region 4:das-land 5:der-planet 6:reserve-kontinent 7:reserve-vertraege 8:reserve-stadt-bei-nacht 9:reserve-windraeder-am-fluss; do cp /tmp/s/${p%%:*}.png $Z/${p%%:*}-${p##*:}.png; done
# ohne Verlust kleiner machen, itch.io nimmt höchstens 3 MB je Bild
python3 -I - $Z/[1-9]-*.png <<'P'
import os, sys
from PIL import Image
for f in sys.argv[1:]:
    Image.open(f).convert('RGB').save(f, optimize=True)
    if os.path.getsize(f) > 2_950_000: print('zu groß:', f)
P
