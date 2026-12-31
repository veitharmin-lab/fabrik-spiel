#!/bin/bash
# Oel Teil 2 neu erzeugen: npm i three esbuild, dann bash los_oel2.sh. Ergebnis in out/oel2/, out/leitungen_oel2.json und out/vorschau_oel2.png.
# Zum Probieren: bash los.sh "" MUSTER, ansehen mit sicht.py. Der Ordner atlas/ enthaelt eine Kopie von atlas.png und atlas.json aus game/pixel/ (nur fuer die Vorschau)
cd "$(dirname "$0")"; mkdir -p out; npx esbuild windmain.js --bundle --format=iife --outfile=windb.js --log-level=error && node windshot.mjs out/w.json "=oel2" && python3 ablegen_oel2.py && { [ ! -f vorschau_oel2.py ] || python3 vorschau_oel2.py; }
