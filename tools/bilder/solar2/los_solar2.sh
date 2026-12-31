#!/bin/bash
# Solar Stufe 2 und 3 neu erzeugen: npm i three esbuild, dann bash los_solar2.sh. Ergebnis in out/solar2/, out/leitungen_solar2.json und out/vorschau_solar2.png.
# Zum Probieren: bash los.sh "" MUSTER
cd "$(dirname "$0")"; mkdir -p out; npx esbuild windmain.js --bundle --format=iife --outfile=windb.js --log-level=error && node windshot.mjs out/w.json "=solar2" && python3 ablegen_solar2.py && python3 vorschau_solar2.py
