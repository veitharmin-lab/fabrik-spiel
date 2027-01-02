#!/bin/bash
# bilder.sh ZIELORDNER STAENDEORDNER [weitere Startargumente, z. B. --sprache=en]: nimmt die Bilder für die Seite auf, 1920x1080.
# STAENDEORDNER hält die zwei späten Spielstände, die nicht im Repository liegen: berge-5-planet-mitte.json und wiese-1-planet-mitte.json. Sie müssen im jetzigen Format sein.
# 1 bis 5 kommen auf die Seite, der Rest ist Reserve. Vorher staende.sh laufen lassen.
for s in berge-5-planet-mitte wiese-1-planet-mitte; do
  [ -f "$2/$s.json" ] || { echo "Spielstand $s.json fehlt im Ordner „$2“. Aufruf: bilder.sh ZIELORDNER STAENDEORDNER [weitere Startargumente]" >&2; exit 1; }
done
Z=$1; E=$(cd "$2" && pwd); shift 2; S=/tmp/s/saves; M=--mouse=1106x817; D=$(cd "$(dirname "$0")" && pwd)
karte() { (cd "$D/../.." && timeout 200 xvfb-run -a -s "-screen 0 1920x1080x24" godot --path . --resolution 1920x1080 -- "--laden=$2" --clip=karte:$3,/tmp/s/$1.png "${@:4}" > /tmp/s/$1.log 2>&1); }
$D/shot.sh 1 --laden=/tmp/s/1.json --zoom=0.75 $M "$@" &
$D/shot.sh 2 --laden=/tmp/s/2.json --zoom=0.66 $M "$@" &
$D/shot.sh 3 --laden=$S/wiese-4-c-mitte.json --zoom=0.055 $M "$@" &
wait
karte 4 "$D/../../tests/spielstaende/ebenen/wueste-2-land-mitte.json" 0 "$@" &
karte 5 "$E/berge-5-planet-mitte.json" 2 "$@" &
karte 6 "$E/wiese-1-planet-mitte.json" 1 "$@" &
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
