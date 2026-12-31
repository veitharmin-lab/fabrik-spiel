#!/bin/bash
# Fertige Bilder, Vorschau, Anleitung und Quelltext ablegen: bash sichern.sh ZIEL (Standard: ui/solar im Projektordner). Erst bash los.sh solar1 laufen lassen.
cd "$(dirname "$0")"; Z=${1:-/mnt/project-files/ui/solar}; mkdir -p "$Z/solar1/symbole" "$Z/quelle1"
cp out/solar1/*.png out/solar1/bilder.json "$Z/solar1/"; cp out/solar1/symbole/*.png "$Z/solar1/symbole/"
cp out/vorschau_solar1.png out/leitungen_solar1.json "$Z/"; [ -f anleitung_solar1.md ] && cp anleitung_solar1.md "$Z/"
for f in *.js *.mjs *.py *.sh package.json; do [ "$f" = windb.js ] || cp "$f" "$Z/quelle1/"; done
