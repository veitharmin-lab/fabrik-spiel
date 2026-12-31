#!/bin/bash
# npm i three esbuild, dann bash los.sh [MUSTER]
cd "$(dirname "$0")"; mkdir -p out; npx esbuild windmain.js --bundle --format=iife --outfile=windb.js --log-level=error && node windshot.mjs out/w.json "$1" && python3 zeig.py
