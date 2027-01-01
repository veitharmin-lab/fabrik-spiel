npx esbuild kitmain.js --bundle --outfile=kitb.js --log-level=error || exit 1
rm -f out/kit_*.json
for i in 0 1 2 3; do node kitshot.mjs $i 4 "$1" & done; wait; python3 atlas.py
