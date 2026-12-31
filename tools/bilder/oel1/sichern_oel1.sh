#!/bin/bash
# Fertige Bilder, Vorschau, Anleitung und Quelltext von Oel Teil 1 ablegen. Erst bash los_oel1.sh laufen lassen.
cd "$(dirname "$0")"; Z=${1:-/mnt/project-files/ui/oel}; mkdir -p "$Z/oel1/symbole" "$Z/quelle1"
cp out/oel1/*.png out/oel1/bilder.json "$Z/oel1/"; cp out/oel1/symbole/*.png "$Z/oel1/symbole/" 2>/dev/null
for f in out/vorschau_oel1.png out/leitungen_oel1.json anleitung_oel1.md; do [ -f $f ] && cp $f "$Z/"; done
for f in *.js *.mjs *.py *.sh package.json; do case $f in windb.js|solar2.js|solar2_farben.js|einbau_wind.py|sichern.sh|ansicht.py) ;; *) cp "$f" "$Z/quelle1/";; esac; done
