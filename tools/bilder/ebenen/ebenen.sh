npx esbuild ebenenmain.js --bundle --outfile=ebenenb.js --log-level=error || exit 1
rm -f ebenen/out/kit_*.json ebenen/out/mund_*.json
for i in 0 1 2 3; do node ebenenshot.mjs $i 4 "$1" & done; wait; python3 ebenenatlas.py
