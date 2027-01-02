#!/bin/bash
# alle.sh STAENDEORDNER [weitere Startargumente, z. B. --sprache=en]: filmt alle sechs Szenen in 1920x1080, danach schnitt.sh ZIEL
# STAENDEORDNER hält den Spielstand wiese-1-planet-mitte.json mit Land, Kontinent und Planet, er liegt nicht im Repository. Er muss im jetzigen Format sein.
[ -f "$1/wiese-1-planet-mitte.json" ] || { echo "Spielstand wiese-1-planet-mitte.json fehlt im Ordner „$1“. Aufruf: alle.sh STAENDEORDNER [weitere Startargumente]" >&2; exit 1; }
E=$(cd "$1" && pwd); shift
cd "$(git rev-parse --show-toplevel)"; F=tools/itch/film.sh; S=/tmp/s/saves; R=1920x1080
printf '[display]\nwindow/size/window_width_override=1920\nwindow/size/window_height_override=1080\n' > override.cfg
trap 'rm -f override.cfg' EXIT
$F a $R --laden=/tmp/s/1.json --clip=fahrt:301,310.5,311,312,1.35,0.85,5 "$@" &
$F bauen $R --laden=$S/wiese-6-0-leer.json --clip=bauen:$S/wiese-6-0-ziel.json "$@" &
$F stadt $R --laden=/tmp/s/f6.json --clip=stadt "$@" &
wait
$F kette $R --laden=/tmp/s/2.json --clip=bogen:335,292,324,292,322,281,1.05,0.8,8 "$@" &
$F rad $R --laden=/tmp/s/2.json --zoom=0.8 --clip="aufstellen:329,283;341,283" "$@" &
$F welt $R "--laden=$E/wiese-1-planet-mitte.json" --clip=hinaus:80,5 "$@" &
wait
