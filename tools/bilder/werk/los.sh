#!/bin/bash
# npm i, dann bash los.sh SATZ [MUSTER] [TEILE] [LAGEN]: zeichnet die Bilder aus SATZ.js, deren Name zum Muster passt, nach out/SATZ/w.json. LAGEN ist ein Muster fuer schnelle Proben.
# Saetze: mine, kraftwerk, band, kabel, kran, verarbeitung, fabriken, wind, oel, labor, bahnhof, kraft2, kraft3, wasser, wahrzeichen
cd "$(dirname "$0")"; mkdir -p "out/$1"
npx esbuild zeichnen.js --bundle --format=iife "--alias:satz=./$1.js" --outfile="out/$1/b.js" --log-level=error && node aufnehmen.mjs "out/$1" "${2:-}" "${3:-8}" "${4:-}"
