#!/bin/bash
# Oel Teil 1 neu erzeugen: npm i three esbuild, Ordner atlas/ mit atlas.png und atlas.json aus game/pixel/ anlegen (nur fuer die Vorschau), dann bash los_oel1.sh.
# Ergebnis in out/oel1/, out/leitungen_oel1.json und out/vorschau_oel1.png. Zum Probieren: bash los.sh "" MUSTER
cd "$(dirname "$0")"; mkdir -p out; npx esbuild windmain.js --bundle --format=iife --outfile=windb.js --log-level=error && node windshot.mjs out/w.json "=oel1" && python3 ablegen_oel1.py && { [ ! -f vorschau_oel1.py ] || python3 vorschau_oel1.py; }
