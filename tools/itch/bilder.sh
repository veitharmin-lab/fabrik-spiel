#!/bin/bash
# bilder.sh ZIELORDNER [weitere Startargumente, z. B. --sprache=en]: nimmt die Bilder für die Seite auf, 1920x1080
Z=$1; shift; S=/tmp/s/saves; M=--mouse=60x880
$(dirname "$0")/shot.sh 1 --laden=/tmp/s/1.json --zoom=0.75 $M "$@" &
$(dirname "$0")/shot.sh 2 --laden=/tmp/s/2.json --zoom=0.66 $M "$@" &
$(dirname "$0")/shot.sh 3 --laden=/tmp/s/3.json --zoom=0.62 $M "$@" &
wait
$(dirname "$0")/shot.sh 4 --laden=$S/wiese-4-c-mitte.json --zoom=0 $M "$@" &
$(dirname "$0")/shot.sh 5 --laden=/tmp/s/2.json --contracts "$@" &
$(dirname "$0")/shot.sh 6 --laden=/tmp/s/6.json --zoom=0.75 $M "$@" &
wait
i=1; for p in 1:fabrik-und-stadt-am-abend 2:windraeder-bauen-in-der-wueste 3:windraeder-am-fluss 4:die-ganze-region 5:vertraege 6:reserve-stadt-bei-nacht; do cp /tmp/s/${p%%:*}.png $Z/$i-${p##*:}.png; i=$((i+1)); done
