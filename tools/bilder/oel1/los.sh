#!/bin/bash
# Alles neu erzeugen: npm i three esbuild. Dann bash los.sh solar1 (rendert und legt nur Solar Stufe 1 ab) oder bash los.sh "1 2 3" (Wellen der Windkraft).
# bash los.sh "" MUSTER rendert nur passende Bilder zum Probieren, nichts wird abgelegt. Der Ordner atlas/ enthaelt eine Kopie von atlas.png und atlas.json aus game/pixel/ (fuer Baender, Kabel usw. in der Vorschau).
cd "$(dirname "$0")"; mkdir -p out; M="$2"; [ "$1" = solar1 ] && M='quarz|glas|modul|wechselrichter|sandspeicher'
npx esbuild windmain.js --bundle --format=iife --outfile=windb.js --log-level=error && node windshot.mjs out/w.json "$M" || exit 1
[ -n "$2" ] || for w in $1; do python3 ablegen.py $w && python3 vorschau.py $w || exit 1; done
