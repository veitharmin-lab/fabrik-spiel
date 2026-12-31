npx esbuild start.js --bundle --outfile=startb.js --log-level=error || exit 1
node startshot.mjs ${1:-0,1,2} && python3 start.py
