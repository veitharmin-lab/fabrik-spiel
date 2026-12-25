#!/bin/bash
S=/tmp/s/saves; R=${1:-1920x1080}
/tmp/s/film.sh a $R --laden=/tmp/s/1.json --clip=fahrt:301,310.5,311,312,1.35,0.85,5 &
/tmp/s/film.sh bauen $R --laden=$S/wiese-6-0-leer.json --clip=bauen:$S/wiese-6-0-ziel.json &
/tmp/s/film.sh stadt $R --laden=/tmp/s/f6.json --clip=stadt &
wait
/tmp/s/film.sh kette $R --laden=/tmp/s/2.json --clip=bogen:335,292,324,292,322,281,1.05,0.8,8 &
/tmp/s/film.sh rad $R --laden=/tmp/s/2.json --zoom=0.8 --clip="aufstellen:329,283;341,283" &
/tmp/s/film.sh region $R --laden=$S/wiese-6-c-mitte.json --clip=region &
wait
echo fertig
