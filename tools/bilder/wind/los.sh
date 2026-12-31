#!/bin/bash
# Alles neu erzeugen: npm i three esbuild, dann bash los.sh "1 2 3" (Wellen, die abgelegt werden). bash los.sh "" MUSTER rendert nur passende Bilder (zum Probieren, nichts wird abgelegt).
cd "$(dirname "$0")"; mkdir -p out; npx esbuild windmain.js --bundle --format=iife --outfile=windb.js --log-level=error && node windshot.mjs out/w.json "$2" || exit 1
[ -n "$2" ] || for w in $1; do python3 ablegen.py $w && python3 vorschau.py $w || exit 1; done
