#!/bin/bash
# Oel Teil 2 auf das Netzlaufwerk: bash sichern.sh ZIEL. Vorher bash los_oel2.sh
cd "$(dirname "$0")"; Z=${1:-/mnt/project-files/ui/oel}; mkdir -p "$Z/oel2/symbole" "$Z/quelle2"
cp out/oel2/*.png out/oel2/bilder.json "$Z/oel2/"; cp out/oel2/symbole/*.png "$Z/oel2/symbole/" 2>/dev/null
cp out/leitungen_oel2.json "$Z/"; for f in out/vorschau_oel2.png anleitung_oel2.md; do [ -f $f ] && cp $f "$Z/"; done
for f in *.js *.mjs *.py *.sh package.json; do [ "$f" = windb.js ] || cp "$f" "$Z/quelle2/"; done
sleep 11; python3 - "$Z" <<'P'
# Das Netzlaufwerk haengt an PNG eigene Angaben an, deshalb Bildpunkte vergleichen statt Dateien
import sys,os,glob
from PIL import Image
Z=sys.argv[1];schlecht=[f for f in glob.glob('out/oel2/**/*.png',recursive=True) if Image.open(f).tobytes()!=Image.open(Z+f[3:]).tobytes()]
print('abgelegt',len(os.listdir(Z+'/oel2')),'von',len(os.listdir('out/oel2')),'- Quelltext',len(os.listdir(Z+'/quelle2')),'Dateien - abweichende Bilder:',schlecht or 'keine')
P
